using System.Collections.Generic;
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
        public bool NoJump; // vanilla flag5 forced false (VortexLarva 428)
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
        public bool HasVortexHornetHover; // 427 special hover/jump branch
        public bool HasVortexHornetQueen; // 426 special hover/attack branch
        public bool HasVortexRifleman; // 425 special hover/jump/volley branch
        public bool HasNebulaPredictor; // 424 ranged attack branch
        public bool HasTwinklePopper; // 409 ranged child-spawn branch
        public bool HasStardustStargazer; // 411 ranged beam branch
        public bool HasSolarDrakanian; // 518 speed-5/.1/.95 profile
        public bool HasSolarDrakomire; // 415 speed-4/.1/.95 profile
        public bool HasGoblinSummoner; // 471 custom AI_003 state block
        public bool DoorPushAllowed; // vanilla flag8
        public bool DoorNeedsBloodMoon; // vanilla flag25 reset gate
        public bool BreaksDoorOnOpen; // GoblinPeon 26 kills the door instead of opening
        public float DoorProgressPerPush; // 5 normally, 6 for GoblinThief 27
        public bool GoblinArmyDayExempt; // NotDiscouraged during invasionType 1
        public bool PirateInvasionDayExempt; // NotDiscouraged during invasionType 3 (212-216)
        public float BaseMaxSpeedPx;
        public float AccelPx;
        public float Drag;
        public float SwipeRangePx;
        public float LungeRangeXPx;
        public float LungeRangeYPx;
        public bool HasLamiaSteering;
        public bool HasWalkingAntlionSteering;
        public bool HasLarvaeAntlionSteering;
        public bool HasDesertScorpionWalk;
        public bool DontStarveDayExempt; // 163/164 NotDiscouraged in Don't Starve worlds
        public bool HasCreeperRecluseShot; // 163/236 Expert Projectile 472 branch
        public bool HasWallTransform; // 163/164/236/239/530 -> wall form
        public string WallTransformTypeId;
        public bool HasScarecrowHop;
        public bool HasSpinningNutcrackerSpeed;
        public bool HasMartianRanged;
        public bool HasPirateRanged;
        public int PirateRangedTypeId;
        public bool HasMartianEngineer;
        public bool HasMartianCloseJump;
        public bool HasGigaZapper;
        public bool HasMartianBusyAction;
        public bool SkipStuckWhileAttacking;
        public bool SkipStuckCounter; // vanilla flag9 (425 reuses ai3 as timer)
        public bool MartianRangedDoubleJitter;
        public bool HasMartianWalkerAim;
        public float MartianRangedFireSpeedPx;
        public float MartianRangedCycleTicks;
        public float MartianRangedFireTick;
        public float MartianRangedCloseRangePx;
        public float MartianRangedMuzzleUpPx;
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
        public float LocalAi3; // Nailhead 463 nail volley cooldown / Goblin Summoner 471 chaos counter
        public float Rotation; // Goblin Summoner 471 / VortexHornet 427 rotation
        public bool GoblinSummonerAirThisTick;
        public bool GoblinSummonerSummonHoldThisTick;
        public bool GoblinChaosBallSpawnRequested;
        public bool GoblinShadowflameSpawnRequested;
        public bool ShotTriggered; // Nailhead volley requested this tick
        public bool ClownBombTriggered;
        public bool ClownTeethTriggered;
        public Vector3 ClownBombVelocityPx;
        public bool SwampAmbushHolding;
        public bool WasWet; // ZombieMerman 586 was swimming last tick
        public bool TransformationTriggered; // Lihzahrd 198 -> LihzahrdCrawler 199
        public float LocalAi0; // 163/236 Expert Projectile 472 charge counter
        public float LocalAi1; // 163/164/236/239/530 wall-transform cooldown
        public float LocalAi2; // Pirate Captain 216 burst count >=20 heavy gate
        public bool PirateRangedHeavyShot;
        public bool CreeperRecluseShotTriggered;
        public Vector3 CreeperRecluseShotVelocityPx;
        public bool WallTransformRequested; // ground creeper -> wall form
        public bool ChaosTeleportRequested;
        public bool MedusaGazeApplied;
        public int MedusaGazeDurationTicks;
        public bool VampireBatTransformTriggered;
        public bool GnomePetrifyTriggered;
        public bool RockGolemProjectileTriggered;
        public bool EngineerTurretSpawnRequested;
        public bool GigaZapperShotTriggered;
        public Vector3 RangedShotVelocityPx;
        public Vector3 RangedShotOffsetPx;
        public float WalkerAimTimer;
        public float WalkerAimAngle;
        public bool VortexHornetQueenShotTriggered;
        public Vector3 VortexHornetQueenShotVelocityPx;
        public Vector3 VortexHornetQueenShotOffsetPx;
        public bool VortexRiflemanShotTriggered;
        public Vector3 VortexRiflemanShotOriginOffsetPx;
        public Vector3 VortexRiflemanShotVelocity0Px;
        public Vector3 VortexRiflemanShotVelocity1Px;
        public Vector3 VortexRiflemanShotVelocity2Px;
        public Vector3 VortexRiflemanShotVelocity3Px;
        public bool NebulaPredictorShotTriggered;
        public Vector3 NebulaPredictorShotOriginOffsetPx;
        public Vector3 NebulaPredictorShotVelocity0Px;
        public Vector3 NebulaPredictorShotVelocity1Px;
        public Vector3 NebulaPredictorShotVelocity2Px;
        public Vector3 NebulaPredictorShotVelocity3Px;
        public bool TwinklePopperSpawnTriggered;
        public Vector3 TwinklePopperSpawnOffsetPx;
        public Vector3 TwinklePopperSpawnVelocityPx;
        public bool StargazerShotTriggered;
        public Vector3 StargazerShotVelocityPx;
        public Vector3 StargazerShotOriginOffsetPx;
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
        public bool WallTransformAvailable;
        public bool MartianAttackLineOfSight;
        public bool MartianCloseLineOfSight;
        public bool EngineerTurretCapReached;
        public int MartianAimStartJitterXPx;
        public int MartianAimStartJitterYPx;
        public int MartianAimFireJitterXPx;
        public int MartianAimFireJitterYPx;
        public int MartianAimFireScaleXPercent;
        public int MartianAimFireScaleYPercent;
        public int MartianAimFireJitter2XPx;
        public int MartianAimFireJitter2YPx;
        public int MartianAimFireScale2XPercent;
        public int MartianAimFireScale2YPercent;
        public int GigaZapperCooldownRoll;
        public bool VortexHornetCenterLineOfSight;
        public IReadOnlyList<Vector3>? VortexHornetNeighborDeltasPx;
        public Vector3 ToTargetCenterPx;
        public Vector3 TargetVelocityPx;
        public Vector2 VortexHornetQueenAttackJitterPx;
        public Vector2 VortexHornetQueenFireJitterPx;
        public Vector2 VortexHornetQueenHitboxSamplePx;
        public bool VortexHornetQueenTargetHidden;
        // Player bottom minus NPC bottom in px, Godot Y-up (vanilla screen
        // delta negated) for 425 hover vertical steering (NPC.cs 49363).
        public float VerticalBottomDeltaPx;
        public int GoblinApparitionCount;
        public int GoblinChaosBallRoll;
        public bool GoblinLandingFloorSolid;
        public bool GoblinBodyOverlapsSolid;
        // Vanilla screen-space jitter (X right, Y down) in px for the 2nd-4th
        // Projectile 577 spread shots (Utils.RandomVector2(-0.8, 0.8)).
        public Vector2 VortexRiflemanShotJitter1Px;
        public Vector2 VortexRiflemanShotJitter2Px;
        public Vector2 VortexRiflemanShotJitter3Px;
        // Vanilla screen-space aim jitter (X right, Y down) in px for 424's
        // attack start/fire aim vector (NPC.cs 50083 / 50309).
        public Vector2 NebulaPredictorAimJitterPx;
        // Vanilla rand.Next(0, 3) rolls for the four Projectile 573 upward
        // initial velocities (NPC.cs 50253).
        public float NebulaPredictorFanRoll0;
        public float NebulaPredictorFanRoll1;
        public float NebulaPredictorFanRoll2;
        public float NebulaPredictorFanRoll3;
        // Vanilla stealth == 0 && itemAnimation == 0 visibility gate.
        public bool NebulaPredictorTargetHidden;
        // Vanilla screen-space aim jitter (X right, Y down) in px for 409's
        // attack start/fire aim vector (NPC.cs 50083 / 50309).
        public Vector2 TwinklePopperAimJitterPx;
        public bool TwinklePopperTargetHidden;
        // Vanilla screen-space aim jitter (X right, Y down) in px for 411's
        // attack start/fire aim vector (NPC.cs 50083 / 50309).
        public Vector2 StargazerAimJitterPx;
        public bool StargazerTargetHidden;
        public bool PirateTargetHidden;
        public int PirateStartJitterXPx;
        public int PirateStartJitterYScreenPx;
        public int PirateFireJitterXPx;
        public int PirateFireJitterYScreenPx;
        public bool Confused;
        public bool CreeperRecluseCanHit;
        public int CreeperRecluseAttackRoll;
        public int CreeperRecluseHitRoll;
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
    // Cavern wall-creepers (NPC.cs 49637-49682, 25150-25194): Expert
    // Projectile 472 charge/shot, transform cooldown and wall proximity.
    public const int Ai003FighterCreeperRecluseAttackRollMin = 180;
    public const int Ai003FighterCreeperRecluseAttackRollMax = 900;
    public const int Ai003FighterCreeperRecluseHitRollMin = 20;
    public const int Ai003FighterCreeperRecluseHitRollMax = 60;
    public const int Ai003FighterCreeperRecluseProjectileDamage = 18;
    public const float Ai003FighterCreeperRecluseProjectileSpeedPx = 8f;
    public const float Ai003FighterCreeperRecluseProjectileLifeSeconds = 1f;
    public const float Ai003FighterCreeperRecluseProjectilePixelSize = 0.03125f;
    public const float Ai003FighterCreeperRecluseProjectileRadius = 0.15f;
    public const int Ai003FighterCreeperRecluseVenomMinTicks = 30;
    public const int Ai003FighterCreeperRecluseVenomMaxTicks = 150;
    public const float Ai003FighterWallTransformCooldownTicks = 12f;

    public static int ResolveAi003CreeperRecluseShotDamage(string? difficulty)
    {
        // GetAttackDamage_ForProjectiles(18,18) then vanilla hostile
        // projectile multiplier (Journey .5, Classic 1, Expert 2, Master 3).
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Mathf.Max(1, (int)(
            Ai003FighterCreeperRecluseProjectileDamage * multiplier));
    }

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
    public const float Ai003FighterVortexLarvaMaxSpeedPx = 0.5f;
    public const float Ai003FighterVortexLarvaAccelPx = 0.03f;
    public const float Ai003FighterVortexLarvaDrag = 0.7f;
    public const float Ai003FighterVortexSoldierMaxSpeedPx = 4f;
    public const float Ai003FighterSolarSolenianMaxSpeedPx = 6f;
    public const float Ai003FighterSolarSolenianAccelPx = 0.15f;
    public const float Ai003FighterSolarSolenianDrag = 0.85f;
    public const float Ai003FighterVortexHornetMaxSpeedPx = 6f;
    public const float Ai003FighterVortexHornetAccelPx = 0.2f;
    public const float Ai003FighterVortexHornetDrag = 0.8f;
    public const float Ai003FighterVortexHornetJumpUpPx = 5f;
    public const float Ai003FighterVortexHornetJumpTargetAbovePx = 114f;
    public const float Ai003FighterVortexHornetHoverGravityPx = 0.1f;
    public const float Ai003FighterVortexHornetHoverMaxFallPx = 4f;
    public const float Ai003FighterVortexHornetSteerDeadzonePx = 20f;
    public const float Ai003FighterVortexHornetHorizontalDamp = 0.98f;
    public const float Ai003FighterVortexHornetVerticalDamp = 0.98f;
    public const float Ai003FighterVortexHornetHorizontalSteerPx = 0.015f;
    public const float Ai003FighterVortexHornetVerticalSteerPx = 0.15f;
    public const float Ai003FighterVortexHornetMaxHorizontalSpeedPx = 6f;
    public const float Ai003FighterVortexHornetMaxVerticalSpeedPx = 6f;
    public const float Ai003FighterVortexHornetSeparationWidthPx = 40f;
    public const float Ai003FighterVortexHornetSeparationPushPx = 0.05f;
    public const float Ai003FighterVortexHornetRotationFactor = 0.1f;
    public const float Ai003FighterVortexHornetQueenMaxSpeedPx = 4f;
    public const float Ai003FighterVortexHornetQueenAccelPx = 0.6f;
    public const float Ai003FighterVortexHornetQueenDrag = 0.95f;
    public const float Ai003FighterVortexHornetQueenHoverOffsetPx = 300f;
    public const float Ai003FighterVortexHornetQueenHoverDeadzonePx = 40f;
    public const float Ai003FighterVortexHornetQueenHoverDamp = 0.98f;
    public const float Ai003FighterVortexHornetQueenHoverAccelPx = 0.2f;
    public const float Ai003FighterVortexHornetQueenHoverMaxSpeedPx = 6f;
    public const float Ai003FighterVortexHornetQueenJumpUpPx = 6f;
    public const float Ai003FighterVortexHornetQueenJumpTargetAbovePx = 131f;
    public const float Ai003FighterVortexHornetQueenFallDamp = 0.85f;
    public const float Ai003FighterVortexHornetQueenFallDampMinUpPx = 0.4f;
    public const float Ai003FighterVortexHornetQueenGravityPx = 0.1f;
    public const float Ai003FighterVortexHornetQueenMaxFallPx = 3f;
    public const float Ai003FighterVortexHornetQueenSeparationWidthPx = 50f;
    public const float Ai003FighterVortexHornetQueenSeparationPushPx = 0.1f;
    public const float Ai003FighterVortexHornetQueenAttackCycleTicks = 60f;
    public const float Ai003FighterVortexHornetQueenFireTick = 59f;
    public const float Ai003FighterVortexHornetQueenJustHitCooldownTicks = 30f;
    public const float Ai003FighterVortexHornetQueenAttackRangePx = 700f;
    public const float Ai003FighterVortexHornetQueenAttackSlow = 0.5f;
    public const float Ai003FighterVortexHornetQueenAttackLead = 0.1f;
    public const float Ai003FighterVortexHornetQueenAttackJitterPx = 40f;
    public const float Ai003FighterVortexHornetQueenAttackDecay = 0.9f;
    public const float Ai003FighterVortexHornetQueenFireSpeedPx = 7f;
    public const float Ai003FighterVortexHornetQueenFireJitterPx = 9f;
    public const float Ai003FighterVortexHornetQueenMuzzleForwardPx = 2f;
    public const float Ai003FighterVortexHornetQueenMuzzleUpPx = 12f;
    public const float Ai003FighterVortexHornetQueenChaseLenienceTicks = 15f;
    public const float Ai003FighterVortexHornetQueenChaseDescentPx = 0.1f;
    // VortexRifleman / Storm Diver 425 (NPC.cs 49341-49466).
    public const float Ai003FighterVortexRiflemanMaxSpeedPx = 6f;
    public const float Ai003FighterVortexRiflemanGravityPx = 0.1f;
    public const float Ai003FighterVortexRiflemanHoverOffsetPx = 300f;
    public const float Ai003FighterVortexRiflemanHoverDeadzonePx = 20f;
    public const float Ai003FighterVortexRiflemanHoverDamp = 0.9f;
    public const float Ai003FighterVortexRiflemanHoverAccelPx = 0.3f;
    public const float Ai003FighterVortexRiflemanHoverMaxSpeedPx = 7f;
    public const float Ai003FighterVortexRiflemanHoverVerticalDamp = 0.8f;
    public const float Ai003FighterVortexRiflemanHoverMaxVerticalSpeedPx = 8f;
    public const float Ai003FighterVortexRiflemanJumpUpPx = 5f;
    public const float Ai003FighterVortexRiflemanJumpTargetAbovePx = 128f;
    public const float Ai003FighterVortexRiflemanSeparationWidthPx = 30f;
    public const float Ai003FighterVortexRiflemanSeparationPushPx = 0.15f;
    public const float Ai003FighterVortexRiflemanAimRangePx = 800f;
    public const float Ai003FighterVortexRiflemanAimTimerMax = 30f;
    public const float Ai003FighterVortexRiflemanAimCycleEnd = 40f;
    public const float Ai003FighterVortexRiflemanCooldownReset = -150f;
    public const float Ai003FighterVortexRiflemanInitialAi3 = -120f;
    public const float Ai003FighterVortexRiflemanMuzzleForwardPx = 30f;
    public const float Ai003FighterVortexRiflemanMuzzleDownPx = 2f;
    public const float Ai003FighterVortexRiflemanFireFallbackSpeedPx = 20f;
    // NebulaPredictor 424 (NPC.cs 49828-50418, projectile 573 AI_102).
    public const float Ai003FighterNebulaPredictorMaxSpeedPx = 1f;
    public const float Ai003FighterNebulaPredictorAccelPx = 0.07f;
    public const float Ai003FighterNebulaPredictorDrag = 0.8f;
    public const float Ai003FighterNebulaPredictorAttackCycleTicks = 180f;
    public const float Ai003FighterNebulaPredictorFireTick = 179f;
    public const float Ai003FighterNebulaPredictorJustHitCooldownTicks = 30f;
    public const float Ai003FighterNebulaPredictorFireSpeedPx = 11f;
    public const float Ai003FighterNebulaPredictorAttackRangePx = 700f;
    public const float Ai003FighterNebulaPredictorAttackSlow = 0.5f;
    public const float Ai003FighterNebulaPredictorAttackLead = 0.1f;
    public const float Ai003FighterNebulaPredictorAttackJitterPx = 40f;
    public const float Ai003FighterNebulaPredictorAttackDecay = 0.9f;
    public const float Ai003FighterNebulaPredictorFanForwardPx = 4f;
    public const float Ai003FighterNebulaPredictorFanDownPx = 6f;
    public const float Ai003FighterNebulaPredictorFanXMinStep = -3f;
    public const float Ai003FighterNebulaPredictorFanXStep = 2f;
    public const float Ai003FighterNebulaPredictorFanSpeedScale = 0.15f;
    public const float Ai003FighterNebulaPredictorFanUpBasePx = 0.1f;
    public const float Ai003FighterNebulaPredictorFanUpStepPx = 0.2f;
    // TwinklePopper 409 (NPC.cs 49828-50418; child NewNPC(410) 50256-50259).
    public const float Ai003FighterTwinklePopperMaxSpeedPx = 2f;
    public const float Ai003FighterTwinklePopperAccelPx = 0.5f;
    public const float Ai003FighterTwinklePopperDrag = 0.8f;
    public const float Ai003FighterTwinklePopperAttackCycleTicks = 60f;
    public const float Ai003FighterTwinklePopperFireTick = 30f;
    public const float Ai003FighterTwinklePopperJustHitCooldownTicks = 30f;
    public const float Ai003FighterTwinklePopperFireSpeedPx = 4f;
    public const float Ai003FighterTwinklePopperAttackRangePx = 700f;
    public const float Ai003FighterTwinklePopperAttackSlow = 0.5f;
    public const float Ai003FighterTwinklePopperAttackLead = 0.1f;
    public const float Ai003FighterTwinklePopperAttackJitterPx = 40f;
    public const float Ai003FighterTwinklePopperAttackDecay = 0.9f;
    public const float Ai003FighterTwinklePopperChildSpawnUpPx = 11f;
    public const float Ai003FighterTwinklePopperChildLaunchUpPx = 6f;
    // StardustStargazer 411 (NPC.cs 49828-50418; Projectile 537 AI_084).
    public const float Ai003FighterStargazerMaxSpeedPx = 2f;
    public const float Ai003FighterStargazerAccelPx = 0.5f;
    public const float Ai003FighterStargazerDrag = 0.8f;
    public const float Ai003FighterStargazerAttackCycleTicks = 330f;
    public const float Ai003FighterStargazerFireTick = 220f;
    public const float Ai003FighterStargazerJustHitCooldownTicks = 30f;
    public const float Ai003FighterStargazerAttackWindowStartTicks = 120f;
    public const float Ai003FighterStargazerAttackWindowEndTicks = 240f;
    public const float Ai003FighterStargazerAttackRangePx = 700f;
    public const float Ai003FighterStargazerAttackSlow = 0.5f;
    public const float Ai003FighterStargazerAttackLead = 0.1f;
    public const float Ai003FighterStargazerAttackJitterPx = 40f;
    public const float Ai003FighterStargazerAttackDecay = 0.9f;
    public const float Ai003FighterStargazerShotSpeedPx = 1f;
    public const float Ai003FighterStargazerDayDiscourageStartTicks = 90f;
    public const float Ai003FighterStargazerDayDiscourageEndTicks = 180f;
    // SolarDrakanian / SolarSpearman 518 (NPC.cs 49145-49188).
    public const float Ai003FighterSolarDrakanianMaxSpeedPx = 5f;
    public const float Ai003FighterSolarDrakanianAccelPx = 0.1f;
    public const float Ai003FighterSolarDrakanianDrag = 0.95f;
    // Solar Drakomire 415 (NPC.cs 49145-49188).
    public const float Ai003FighterSolarDrakomireMaxSpeedPx = 4f;
    public const float Ai003FighterSolarDrakomireAccelPx = 0.1f;
    public const float Ai003FighterSolarDrakomireDrag = 0.95f;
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
    public const float Ai003FighterGoblinSummonerGroundKnockbackResist = 0.35f;
    public const float Ai003FighterGoblinSummonerAirDefenseMultiplier = 1.1f;
    public const int Ai003FighterGoblinSummonerSummonDefenseBonus = 10;
    public const int Ai003FighterGoblinSummonerMaxApparitions = 10;
    public const int Ai003FighterGoblinSummonerSummonStartTicks = 180;
    public const int Ai003FighterGoblinSummonerSummonApparitionTick = 60;
    public const int Ai003FighterGoblinSummonerSummonEndTick = 90;
    public const int Ai003FighterGoblinSummonerOverflowTicks = 360;
    public const float Ai003FighterGoblinSummonerHomingBaseSpeedPx = 8f;
    public const float Ai003FighterGoblinSummonerHomingDistanceDivisorPx = 200f;
    public const float Ai003FighterGoblinSummonerHomingLandingRangePx = 500f;
    public const float Ai003FighterGoblinSummonerAscendAccelPx = 0.2f;
    public const float Ai003FighterGoblinSummonerAscendMaxSpeedPx = 10f;
    public const float Ai003FighterGoblinSummonerAscendHorizontalDrag = 0.99f;
    public const float Ai003FighterGoblinSummonerDescendTriggerBelowPx = 200f;
    public const float Ai003FighterGoblinSummonerDashAccelPx = 0.3f;
    public const float Ai003FighterGoblinSummonerDashMaxSpeedPx = 10f;
    public const float Ai003FighterGoblinSummonerDashVerticalDrag = 0.9f;
    public const float Ai003FighterGoblinSummonerDashTurnBehindPx = 300f;
    public const float Ai003FighterGoblinSummonerDashHomingRangePx = 800f;
    public const float Ai003FighterGoblinSummonerDescendAccelPx = 0.1f;
    public const float Ai003FighterGoblinSummonerDescendSpeedLimitPx = 4f;
    public const float Ai003FighterGoblinSummonerDescendSpeedDrag = 0.9f;
    public const float Ai003FighterGoblinSummonerDescendMaxTicks = 300f;
    public const float Ai003FighterGoblinSummonerDescendBelowTargetPx = 200f;
    public const float Ai003FighterGoblinSummonerSummonHorizontalDrag = 0.8f;
    public const float Ai003FighterGoblinSummonerAirLauncherUpPx = 3f;
    public const float Ai003FighterGoblinSummonerApparitionOffsetUpPx = 52f;
    public const float Ai003FighterGoblinSummonerAirChaseRangePx = 800f;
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

    // Martian Madness AI_003 branches (NPC.cs 48743-50427, 50742-50783).
    public const float Ai003FighterMartianEngineerMaxSpeedPx = 1.5f;
    public const float Ai003FighterMartianEngineerAccelPx = 0.15f;
    public const float Ai003FighterMartianEngineerDrag = 0.7f;
    public const float Ai003FighterMartianEngineerDeployLimitTicks = 60f;
    public const float Ai003FighterMartianEngineerDeploySpawnTick = 30f;
    public const float Ai003FighterMartianEngineerDeployCooldownTicks = -120f;
    public const float Ai003FighterMartianEngineerJustHitTicks = -30f;
    public const float Ai003FighterMartianRangedAttackCycleTicks = 80f;
    public const float Ai003FighterMartianRangedFireTick = 40f;
    public const float Ai003FighterMartianRangedMaxSpeedPx = 2f;
    public const float Ai003FighterMartianRangedAccelPx = 0.5f;
    public const float Ai003FighterMartianRangedDrag = 0.8f;
    public const float Ai003FighterMartianRangedCloseRangePx = 300f;
    public const float Ai003FighterMartianRangedMaxRangePx = 700f;
    public const float Ai003FighterMartianRangedJustHitTicks = 30f;
    public const int Ai003FighterMartianRangedStartJitterPx = 40;
    public const int Ai003FighterMartianRangedFireJitterPx = 100;
    public const float Ai003FighterMartianRangedFireJitterScale = 0.4f;
    public const float Ai003FighterMartianRangedFireScaleMin = 85f;
    public const float Ai003FighterMartianRangedFireScaleMax = 115f;
    public const float Ai003FighterMartianRangedFireScaleFactor = 0.01f;
    public const float Ai003FighterMartianRangedMuzzleDownPx = 6f;
    public const float Ai003FighterMartianRangedFireJitter2Scale = 0.6f;
    public const float Ai003FighterMartianRangedFireScale2Min = 85f;
    public const float Ai003FighterMartianRangedFireScale2Max = 115f;
    public const float Ai003FighterMartianRangedFireScale2Factor = 0.015f;
    public const float Ai003FighterMartianWalkerMuzzleUpPx = 35f;
    public const float Ai003FighterMartianWalkerCycleTicks = 15f;
    public const float Ai003FighterMartianWalkerFireTick = 7f;
    public const float Ai003FighterMartianWalkerCloseRangePx = 400f;
    public const float Ai003FighterMartianWalkerAimIntervalTicks = 6f;
    public const float Ai003FighterMartianGigaCycleTicks = 20f;
    public const float Ai003FighterMartianGigaJustHitTicks = -30f;
    public const float Ai003FighterMartianGigaBaseCooldownTicks = -10f;
    public const float Ai003FighterMartianGigaCooldownStepTicks = -10f;
    public const float Ai003FighterMartianCloseJumpRangeXPx = 100f;
    public const float Ai003FighterMartianCloseJumpRangeYPx = 50f;
    public const float Ai003FighterMartianCloseJumpUpPx = 4f;
    public const float Ai003FighterMartianCloseJumpMaxSpeedPx = 3f;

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
    private int _ai003FighterCreeperRecluseShotsFired;
    private int _ai003WallTransforms;
    private int _ai003FighterRockGolemShotsFired;
    private int _ai003FighterRockGolemLastShotDamage;
    private Vector3 _ai003FighterRockGolemLastShotVelocityPx;
    private int _ai003FighterRockGolemBouldersSpawned;
    private int _ai003DesertScorpionWallTransforms;
    private bool _ai003FighterGroundedLastTick;
    public int Ai003GoblinChaosBallRollOverride { get; set; } = -1;

    public bool IsAi003Fighter => _ai003FighterActive;
    public bool Ai003HasGoblinSummoner => _ai003FighterProfile.HasGoblinSummoner;
    public bool Ai003Grounded => _ai003FighterGroundedLastTick;
    public bool Ai003GoblinAirThisTick => _ai003FighterState.GoblinSummonerAirThisTick;
    public Ai003FighterProfile Ai003Profile => _ai003FighterProfile;
    public Ai003FighterState Ai003State => _ai003FighterState;
    public float Ai003BaseMaxSpeedPx => _ai003FighterProfile.BaseMaxSpeedPx;
    public float Ai003BaseAccelPx => _ai003FighterProfile.AccelPx;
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
    public bool Ai003PirateInvasionDayExempt => _ai003FighterProfile.PirateInvasionDayExempt;
    public bool Ai003HasPirateRanged => _ai003FighterProfile.HasPirateRanged;
    public int Ai003PirateRangedTypeId => _ai003FighterProfile.PirateRangedTypeId;
    public Vector3 Ai003FighterDisplayVelocity => _ai003FighterDisplayVelocity;
    public int Ai003LihzahrdTransforms => _ai003FighterLihzahrdTransforms;
    public int Ai003DesertScorpionWallTransforms =>
        _ai003DesertScorpionWallTransforms;
    public int Ai003WallTransforms => _ai003WallTransforms;
    public int Ai003CreeperRecluseShotsFired =>
        _ai003FighterCreeperRecluseShotsFired;
    public float Ai003LocalAi0 => _ai003FighterState.LocalAi0;
    public float Ai003LocalAi1 => _ai003FighterState.LocalAi1;
    public bool Ai003WallTransformRequested =>
        _ai003FighterState.WallTransformRequested;
    public bool Ai003CreeperRecluseShotTriggered =>
        _ai003FighterState.CreeperRecluseShotTriggered;
    public bool Ai003HasLamiaSteering => _ai003FighterProfile.HasLamiaSteering;
    public bool Ai003HasWalkingAntlionSteering =>
        _ai003FighterProfile.HasWalkingAntlionSteering;
    public bool Ai003HasLarvaeAntlionSteering =>
        _ai003FighterProfile.HasLarvaeAntlionSteering;
    public bool Ai003HasDesertScorpionWalk =>
        _ai003FighterProfile.HasDesertScorpionWalk;
    public bool Ai003HasCreeperRecluseShot =>
        _ai003FighterProfile.HasCreeperRecluseShot;
    public bool Ai003HasWallTransform => _ai003FighterProfile.HasWallTransform;
    public string Ai003WallTransformTypeId =>
        _ai003FighterProfile.WallTransformTypeId;
    public bool Ai003DontStarveDayExempt =>
        _ai003FighterProfile.DontStarveDayExempt;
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
            bool noJump = false,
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
            bool vortexHornet = false,
            bool vortexHornetQueen = false,
            bool vortexRifleman = false,
            bool nebulaPredictor = false,
            bool twinklePopper = false,
            bool stardustStargazer = false,
            bool solarDrakanian = false,
            bool solarDrakomire = false,
            bool goblinSummoner = false,
            bool breaksDoorOnOpen = false,
            float doorProgressPerPush = Ai003FighterDoorProgressPerPush,
            bool goblinArmyDayExempt = false,
            bool pirateInvasionDayExempt = false,
            float lungeRangeX = Ai003FighterLungeHorizontalLimitPx,
            float lungeRangeY = Ai003FighterLungeVerticalLimitPx,
            bool lamiaSteering = false,
            bool walkingAntlionSteering = false,
            bool larvaeAntlionSteering = false,
            bool desertScorpionWalk = false,
            bool dontStarveDayExempt = false,
            bool creeperRecluseShot = false,
            string wallTransformTypeId = "",
            bool scarecrowHop = false,
            bool spinningNutcrackerSpeed = false,
            bool martianRanged = false,
            bool pirateRanged = false,
            int pirateRangedTypeId = 0,
            bool martianEngineer = false,
            bool martianCloseJump = false,
            bool gigaZapper = false,
            bool martianBusyAction = false,
            bool skipStuckWhileAttacking = false,
            bool skipStuckCounter = false,
            bool martianRangedDoubleJitter = false,
            bool martianWalkerAim = false,
            float martianRangedFireSpeed = 11f,
            float martianRangedCycleTicks = Ai003FighterMartianRangedAttackCycleTicks,
            float martianRangedFireTick = Ai003FighterMartianRangedFireTick,
            float martianRangedCloseRangePx = Ai003FighterMartianRangedCloseRangePx,
            float martianRangedMuzzleUpPx = -Ai003FighterMartianRangedMuzzleDownPx) =>
            new()
            {
                Valid = true,
                IsMummy = mummy,
                DarkMummy = darkMummy,
                CanLunge = canLunge,
                DayDiscouragedImmune = dayImmune,
                DontStarveDayExempt = dontStarveDayExempt,
                HasCreeperRecluseShot = creeperRecluseShot,
                HasWallTransform = !string.IsNullOrEmpty(wallTransformTypeId),
                WallTransformTypeId = wallTransformTypeId ?? "",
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
                NoJump = noJump,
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
                HasVortexHornetHover = vortexHornet,
                HasVortexHornetQueen = vortexHornetQueen,
                HasVortexRifleman = vortexRifleman,
                HasNebulaPredictor = nebulaPredictor,
                HasTwinklePopper = twinklePopper,
                HasStardustStargazer = stardustStargazer,
                HasSolarDrakanian = solarDrakanian,
                HasSolarDrakomire = solarDrakomire,
                HasGoblinSummoner = goblinSummoner,
                BreaksDoorOnOpen = breaksDoorOnOpen,
                DoorProgressPerPush = doorProgressPerPush,
                GoblinArmyDayExempt = goblinArmyDayExempt,
                PirateInvasionDayExempt = pirateInvasionDayExempt,
                DoorPushAllowed = doorPushAllowed && !swipe,
                BaseMaxSpeedPx = maxSpeed,
                AccelPx = mummy ? Ai003FighterMummyAccelPx : accel,
                Drag = drag,
                SwipeRangePx = swipe ? swipeRange : 0f,
                LungeRangeXPx = lungeRangeX,
                LungeRangeYPx = lungeRangeY,
                HasLamiaSteering = lamiaSteering,
                HasWalkingAntlionSteering = walkingAntlionSteering,
                HasLarvaeAntlionSteering = larvaeAntlionSteering,
                HasDesertScorpionWalk = desertScorpionWalk,
                HasScarecrowHop = scarecrowHop,
                HasSpinningNutcrackerSpeed = spinningNutcrackerSpeed,
                HasMartianRanged = martianRanged,
                HasPirateRanged = pirateRanged,
                PirateRangedTypeId = pirateRangedTypeId,
                HasMartianEngineer = martianEngineer,
                HasMartianCloseJump = martianCloseJump,
                HasGigaZapper = gigaZapper,
                HasMartianBusyAction = martianBusyAction,
                SkipStuckWhileAttacking = skipStuckWhileAttacking,
                SkipStuckCounter = skipStuckCounter,
                MartianRangedDoubleJitter = martianRangedDoubleJitter,
                HasMartianWalkerAim = martianWalkerAim,
                MartianRangedFireSpeedPx = martianRangedFireSpeed,
                MartianRangedCycleTicks = martianRangedCycleTicks,
                MartianRangedFireTick = martianRangedFireTick,
                MartianRangedCloseRangePx = martianRangedCloseRangePx,
                MartianRangedMuzzleUpPx = martianRangedMuzzleUpPx,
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

            // Vortex Larva 428 (Lunar Events): slow speed branch .5/.03/.7,
            // flag8=false (no door), flag10=true stuck counter,
            // DespawnEncouragement_NotDiscouraged always true (dayImmune), and
            // flag5 forced false -> no obstacle/rest/ledge/Expert/lunge jumps.
            "LunarEnemy_428" or "VortexLarva" =>
                P(Ai003FighterVortexLarvaMaxSpeedPx, dayImmune: true,
                    doorPushAllowed: false, noJump: true,
                    accel: Ai003FighterVortexLarvaAccelPx,
                    drag: Ai003FighterVortexLarvaDrag),

            // VortexSoldier 429 (runtime TypeId Vortexian, Lunar Events):
            // speed-4 standard branch (accel .07, drag .8), flag8=true door
            // push with flag25=false, flag10=true stuck counter, normal jumps,
            // DespawnEncouragement_NotDiscouraged always true (dayImmune).
            "LunarEnemy_429" or "VortexSoldier" or "Vortexian" =>
                P(Ai003FighterVortexSoldierMaxSpeedPx, dayImmune: true),

            // Selenian 419 (runtime TypeId SolarSolenian, Lunar Events):
            // speed-6 branch (accel .15, drag .85), flag8=false, flag10=true
            // stuck counter, normal flag5 jumps, DespawnEncouragement case 419
            // NotDiscouraged always true (dayImmune). Its dash pre-AI branch
            // lives in LunarEnemy.Ai003Solenian.
            "LunarEnemy_419" or "SolarSolenian" or "Selenian" =>
                P(Ai003FighterSolarSolenianMaxSpeedPx, dayImmune: true,
                    doorPushAllowed: false,
                    accel: Ai003FighterSolarSolenianAccelPx,
                    drag: Ai003FighterSolarSolenianDrag),

            // VortexHornet 427 (Alien Hornet, Lunar Events): speed-6 branch
            // (accel .2, drag .8), flag8=false, flag10=true stuck counter,
            // normal flag5 jumps, NotDiscouraged day immunity, and the
            // airborne hover/jump special branch after speed.
            "LunarEnemy_427" or "VortexHornet" =>
                P(Ai003FighterVortexHornetMaxSpeedPx, dayImmune: true,
                    doorPushAllowed: false,
                    accel: Ai003FighterVortexHornetAccelPx,
                    drag: Ai003FighterVortexHornetDrag,
                    vortexHornet: true),

            // VortexHornetQueen 426 (Alien Queen, Lunar Events): flag8=false,
            // flag10 disabled while ai2>0 (SkipStuckWhileAttacking), day
            // discouraged (not in NotDiscouraged cases), busy-action idle skip
            // while ai2>0, custom 4/.6/.95 speed and 60-tick attack cycle in
            // LunarEnemy.StepLunarAi003HornetQueenTick.
            "LunarEnemy_426" or "VortexHornetQueen" =>
                P(Ai003FighterVortexHornetQueenMaxSpeedPx,
                    doorPushAllowed: false,
                    accel: Ai003FighterVortexHornetQueenAccelPx,
                    drag: Ai003FighterVortexHornetQueenDrag,
                    martianBusyAction: true,
                    skipStuckWhileAttacking: true,
                    vortexHornetQueen: true),

            // VortexRifleman 425 (Storm Diver, Lunar Events): speed-6 branch
            // (.07 accel, .8 overspeed drag), flag8=false no door, flag9=true
            // skips the generic stuck counter (ai3 is the -150..40 attack
            // timer), NotDiscouraged always true (DespawnEncouragement case
            // 425), busy-action idle skip while ai2>0, and the special
            // hover/jump/4x Projectile 577 branch in
            // LunarEnemy.StepLunarAi003RiflemanTick.
            "LunarEnemy_425" or "VortexRifleman" or "StormDiver" =>
                P(Ai003FighterVortexRiflemanMaxSpeedPx, dayImmune: true,
                    doorPushAllowed: false, martianBusyAction: true,
                    vortexRifleman: true, skipStuckCounter: true),

            // NebulaPredictor 424 (Predictor, Lunar Events): flag8=false no
            // door, flag10 disabled while ai2>0 (SkipStuckWhileAttacking),
            // NotDiscouraged day-immune (excluded from the day check),
            // CanBeBusyWithAction idle skip while ai2>0, speed 1/.07/.8 and
            // ranged attack with 4x Projectile 573 inside ranged block
            // 49828-50418 / LunarEnemy.StepLunarAi003PredictorTick.
            "LunarEnemy_424" or "NebulaPredictor" or "NebulaSoldier" =>
                P(Ai003FighterNebulaPredictorMaxSpeedPx, dayImmune: true,
                    doorPushAllowed: false, martianBusyAction: true,
                    skipStuckWhileAttacking: true,
                    nebulaPredictor: true),

            // TwinklePopper 409 (Twinkle Popper, Lunar Events): flag8=false
            // no door, flag10 disabled while ai2>0, NotDiscouraged day case
            // 409, CanBeBusyWithAction 409, movement 2/.5/.8 inside ranged
            // block only while ai2<=0, 60-tick child-spawn attack firing at
            // ai1==30 in LunarEnemy.StepLunarAi003TwinklePopperTick.
            "LunarEnemy_409" or "StardustTwinklePopper" or "TwinklePopper" =>
                P(Ai003FighterTwinklePopperMaxSpeedPx, dayImmune: true,
                    doorPushAllowed: false,
                    accel: Ai003FighterTwinklePopperAccelPx,
                    drag: Ai003FighterTwinklePopperDrag,
                    martianBusyAction: true,
                    skipStuckWhileAttacking: true,
                    twinklePopper: true),

            // StardustStargazer 411 (Stargazer/StardustSoldier, Lunar Events):
            // flag8=false no door, flag10 disabled while ai2>0, busy-action
            // true, speed 2/.5/.8 inside the 330-tick ranged block while
            // ai2<=0 or ai1 outside [120,240), fire Projectile 537 at
            // ai1==220, and day-discouraged only while 90<=ai1<180
            // (NotDiscouraged 50825 special case).
            "LunarEnemy_411" or "StardustStargazer" or "Stargazer" or
                "StardustSoldier" =>
                P(Ai003FighterStargazerMaxSpeedPx, dayImmune: true,
                    doorPushAllowed: false,
                    accel: Ai003FighterStargazerAccelPx,
                    drag: Ai003FighterStargazerDrag,
                    martianBusyAction: true,
                    skipStuckWhileAttacking: true,
                    stardustStargazer: true),

            // SolarDrakanian / SolarSpearman 518 (Solar Pillar): speed-5
            // branch (accel .1, drag .95), flag8=true door push with
            // flag25=false, flag10 stuck counter, normal flag5 jumps, and
            // daytime surface-discouraged (not in NotDiscouraged cases).
            "LunarEnemy_518" or "SolarDrakanian" or "SolarSpearman" or
                "Drakanian" =>
                P(Ai003FighterSolarDrakanianMaxSpeedPx,
                    accel: Ai003FighterSolarDrakanianAccelPx,
                    drag: Ai003FighterSolarDrakanianDrag,
                    solarDrakanian: true),

            // Solar Drakomire 415 (Solar Pillar): speed-4 branch (accel .1,
            // drag .95), flag8=false no door, flag10=true stuck counter,
            // normal flag5 jumps, NotDiscouraged day immunity (case 415) and
            // CanBeBusyWithAction (ai[2] > 0 rider/flare charge busy skip).
            // Its vanilla pre-AI rider-hide and ai[2] charge/516-spawn branch
            // lives in LunarEnemy.Ai003Drakomire.
            "LunarEnemy_415" or "SolarDrakomire" or "Drakomire" =>
                P(Ai003FighterSolarDrakomireMaxSpeedPx, dayImmune: true,
                    doorPushAllowed: false,
                    accel: Ai003FighterSolarDrakomireAccelPx,
                    drag: Ai003FighterSolarDrakomireDrag,
                    martianBusyAction: true,
                    solarDrakomire: true),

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
            // Goblin Summoner 471: default speed 1/.07/.8, flag8=false,
            // day exemption only while the Goblin Army invasion is active,
            // and the custom ai[3] state block in AI_003_Fighters.
            "GoblinSummoner" => P(1f, doorPushAllowed: false,
                goblinArmyDayExempt: true, skipStuckCounter: true,
                goblinSummoner: true),
            "GoblinScout" => P(Ai003FighterGoblinScoutMaxSpeedPx,
                dayImmune: true),

            // Pirate invasion melee crew (NPC.cs 9564-9587, 48689-48726):
            // Deckhand 212 uses the 2/.07/.8 speed branch (no reversal .99)
            // with flag8=true door pushing; Corsair 213 uses 3/.07/.8 with
            // grounded reversal .99 (same steering as Lamia 528/529). Both are
            // day-discouraged normally but NotDiscouraged during Pirate
            // invasionType 3 (NPC.cs 50825 212-216 exemption).
            "PirateEnemy_212" => P(2f, pirateInvasionDayExempt: true),
            "PirateEnemy_213" => P(3f, lamiaSteering: true,
                pirateInvasionDayExempt: true),

            // Pirate invasion ranged crew (NPC.cs 9588-9624, 49828-50427):
            // Deadeye 214 2/.09/.8 cycle50 fire25 speed10 proj180 25 dmg;
            // Crossbower 215 1.5/.08/.8 cycle90 fire45 speed14 proj82 35 dmg;
            // Captain 216 1/.07/.8 cycle9 normal (speed9 proj180 30) then
            // localAI2>=20 heavy cycle180-20*localAI3 min60 (speed15 proj240
            // 100 dmg). flag8=false (no door push), day-discouraged normally,
            // Pirate invasionType 3 exempt, busy action while drawing.
            "PirateEnemy_214" => P(2f, doorPushAllowed: false,
                accel: 0.09f, drag: 0.8f, pirateRanged: true,
                pirateRangedTypeId: 214, pirateInvasionDayExempt: true,
                martianBusyAction: true, skipStuckWhileAttacking: true),
            "PirateEnemy_215" => P(1.5f, doorPushAllowed: false,
                accel: 0.08f, drag: 0.8f, pirateRanged: true,
                pirateRangedTypeId: 215, pirateInvasionDayExempt: true,
                martianBusyAction: true, skipStuckWhileAttacking: true),
            "PirateEnemy_216" => P(1f, doorPushAllowed: false,
                accel: 0.07f, drag: 0.8f, pirateRanged: true,
                pirateRangedTypeId: 216, pirateInvasionDayExempt: true,
                martianBusyAction: true, skipStuckWhileAttacking: true),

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

            // Desert AI_003 fighters (NPC.cs 48689/48711/49093/49145/49671):
            // 528/529 Lamia speed 3/.07/.8 reversal .99, day-immune, no door;
            // 530 ScorpionWalk speed 2/.07/.8 + localAI1 wall-transform to 531;
            // 532 DesertBeast speed 5/.15/.98, day-immune, no door;
            // 534 DemonTaxCollector generic speed 1/.07/.8 normal door/day;
            // 580/508 Walking/GiantWalkingAntlion and 582 LarvaeAntlion use
            // custom speed-scaled steering branches, day-immune, no door.
            "DesertLamiaLight" or "DesertLamiaDark" => P(3f,
                dayImmune: true, doorPushAllowed: false,
                lamiaSteering: true),
            "DesertScorpionWalk" => P(2f, dayImmune: true,
                doorPushAllowed: false, desertScorpionWalk: true,
                wallTransformTypeId: "DesertScorpionWall"),
            // Cavern wall-creepers (NPC.cs 48338, 48711/48743, 49637-49682,
            // 50823): ground forms toggle to wall forms when >4 cells around
            // center have walls and are not confused, with 12-tick localAI[1]
            // cooldown. BlackRecluse 163 / JungleCreeper 236 fire Expert
            // Projectile 472 (18 dmg, 8 px/tick, Venom 30..149) after localAI0
            // crosses rand(180..899); 163/164/239 set flag8=false; 163/164
            // are NotDiscouraged only in Dont Starve worlds; 239 always is.
            "BlackRecluse" => P(2f, doorPushAllowed: false,
                dontStarveDayExempt: true, creeperRecluseShot: true,
                wallTransformTypeId: "BlackRecluseWall"),
            "WallCreeper" => P(1.5f, doorPushAllowed: false,
                dontStarveDayExempt: true,
                wallTransformTypeId: "WallCreeperWall"),
            "JungleCreeper" => P(2f, creeperRecluseShot: true,
                wallTransformTypeId: "JungleCreeperWall"),
            "BloodCrawler" => P(1.5f, dayImmune: true, doorPushAllowed: false,
                wallTransformTypeId: "BloodCrawlerWall"),
            "DesertBeast" => P(5f, dayImmune: true,
                doorPushAllowed: false, accel: 0.15f, drag: 0.98f),
            "DemonTaxCollector" => P(1f),
            "WalkingAntlion" or "GiantWalkingAntlion" => P(3.5f,
                dayImmune: true, doorPushAllowed: false,
                walkingAntlionSteering: true),
            "LarvaeAntlion" => P(3f, dayImmune: true,
                doorPushAllowed: false, larvaeAntlionSteering: true),

            // Mummies (NPC.cs 48936-48957): base 1 -> 2 below half life;
            // all mummies skip daytime discouragement.
            "Mummy" or "LightMummy" => P(1f, mummy: true, dayImmune: true),
            "DarkMummy" or "BloodMummy" =>
                P(1f, mummy: true, darkMummy: true, dayImmune: true),

            // Squirrels converted by AI_007 CritterThatCanTurnOnPlayers
            // (NPC.cs 45147-45170 / 50823-50835): generic 1/.07/.8 fighter,
            // flag8=false (no door pushing), non-discouraged in daylight via
            // the DespawnEncouragement default CritterThatCanTurnOnPlayers branch.
            "Squirrel" or "SquirrelRed" or "SquirrelGold" or
                "GemSquirrelAmethyst" or "GemSquirrelTopaz" or
                "GemSquirrelSapphire" or "GemSquirrelEmerald" or
                "GemSquirrelRuby" or "GemSquirrelDiamond" or
                "GemSquirrelAmber" =>
                P(1f, dayImmune: true, doorPushAllowed: false),
            // Pumpkin / Frost Moon ground AI_003 roster (NPC.cs 48711-48960):
            // Scarecrow 305-309 use the friction/short-hop branch (max speed
            // 2/1.25/2.25/1.5/1, flag8=false, no door push); 310-314 use the
            // standard speed branch with the same per-variant speed table.
            "MoonEnemy_305" or "Scarecrow1" =>
                P(2f, doorPushAllowed: false, scarecrowHop: true),
            "MoonEnemy_306" or "Scarecrow2" =>
                P(1.25f, doorPushAllowed: false, scarecrowHop: true),
            "MoonEnemy_307" or "Scarecrow3" =>
                P(2.25f, doorPushAllowed: false, scarecrowHop: true),
            "MoonEnemy_308" or "Scarecrow4" =>
                P(1.5f, doorPushAllowed: false, scarecrowHop: true),
            "MoonEnemy_309" or "Scarecrow5" =>
                P(1f, doorPushAllowed: false, scarecrowHop: true),
            "MoonEnemy_310" or "Scarecrow6" => P(2f),
            "MoonEnemy_311" or "Scarecrow7" => P(1.25f),
            "MoonEnemy_312" or "Scarecrow8" => P(2.25f),
            "MoonEnemy_313" or "Scarecrow9" => P(1.5f),
            "MoonEnemy_314" or "Scarecrow10" => P(1f),

            // Splinterling 326, Gingerbread Man 342, Yeti 343, Nutcracker 348
            // and Krampus 351 use the speed-2 branch (accel .07, drag .8);
            // Yeti/Nutcracker/Krampus are flag8=false (no door push).
            "MoonEnemy_326" or "Splinterling" => P(2f),
            "MoonEnemy_342" or "GingerbreadMan" => P(1.5f),
            "MoonEnemy_343" or "Yeti" => P(2f, doorPushAllowed: false),
            "MoonEnemy_348" or "Nutcracker" => P(2f, doorPushAllowed: false),

            // Spinning Nutcracker 349: speed-6 branch with grounded x0.99
            // counter-drag before accel .07 and x0.8 over-speed drag.
            "MoonEnemy_349" or "NutcrackerSpinning" =>
                P(6f, doorPushAllowed: false, spinningNutcrackerSpeed: true),

            "MoonEnemy_338" or "ZombieElf" => P(1.75f),
            "MoonEnemy_339" or "ZombieElfBeard" => P(1.25f),
            "MoonEnemy_340" or "ZombieElfGirl" => P(2f),
            "MoonEnemy_351" or "Krampus" => P(2f, doorPushAllowed: false),

            // Martian Madness AI_003 roster (NPC.cs 48743-50427):
            // 381/382 flag17 ranged branch (cycle 80, fire tick 40, speed
            // 11/7, max 2/.5/.8, flag8=false, skip stuck while drawing).
            "MartianEnemy_381" or "BrainScrambler" => P(2f,
                doorPushAllowed: false, accel: 0.5f,
                martianRanged: true, martianBusyAction: true,
                skipStuckWhileAttacking: true, martianRangedFireSpeed: 11f),
            "MartianEnemy_382" or "RayGunner" => P(2f,
                doorPushAllowed: false, accel: 0.5f,
                martianRanged: true, martianBusyAction: true,
                skipStuckWhileAttacking: true, martianRangedFireSpeed: 7f),
            // 383 Officer: generic speed 1/.07/.8, flag8=false, bubble external.
            "MartianEnemy_383" or "MartianOfficer" => P(1f,
                doorPushAllowed: false, martianBusyAction: true),
            // 385 Gray Grunt: speed 1.8/.07/.8 + close-range jump.
            "MartianEnemy_385" or "GrayGrunt" => P(1.8f,
                martianCloseJump: true, martianBusyAction: true),
            // 386 Engineer: custom 1.5/.15/.7 while ai[2]<=0, flag8=false,
            // ai[2] deploy timer 0..60/-120/-30 and turret at 30.
            "MartianEnemy_386" or "MartianEngineer" => P(1.5f,
                doorPushAllowed: false, accel: 0.15f, drag: 0.7f,
                martianEngineer: true, martianBusyAction: true),
            // 389 Gigazapper: speed 2.25/.07/.8, flag8=true, close jump and
            // ai[2] 20-tick spear timer/projectile 437.
            "MartianEnemy_389" or "GigaZapper" => P(2.25f,
                martianCloseJump: true, gigaZapper: true,
                martianBusyAction: true),
            // 391 Scutlix: speed 5/.25/.7, flag8=false.
            "MartianEnemy_391" or "Scutlix" => P(5f,
                doorPushAllowed: false, accel: 0.25f, drag: 0.7f,
                martianBusyAction: true),
            // 520 Martian Walker: special AI_003 ranged branch, flag17
            // 4/1/.7, cycle 15 / fire tick 7, speed 8, double jitter/scale,
            // muzzle 35 px above center, 400 px close LOS, walker aim timer.
            "MartianEnemy_520" or "MartianWalker" => P(4f,
                doorPushAllowed: false, accel: 1f, drag: 0.7f,
                martianRanged: true, martianBusyAction: true,
                skipStuckWhileAttacking: true, martianRangedDoubleJitter: true,
                martianWalkerAim: true, martianRangedFireSpeed: 8f,
                martianRangedCycleTicks:
                    Ai003FighterMartianWalkerCycleTicks,
                martianRangedFireTick: Ai003FighterMartianWalkerFireTick,
                martianRangedCloseRangePx:
                    Ai003FighterMartianWalkerCloseRangePx,
                martianRangedMuzzleUpPx:
                    Ai003FighterMartianWalkerMuzzleUpPx),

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
}
