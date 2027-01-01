using Godot;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

public partial class Enemy
{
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
        state.CreeperRecluseShotTriggered = false;
        state.CreeperRecluseShotVelocityPx = Vector3.Zero;
        state.WallTransformRequested = false;
        state.ChaosTeleportRequested = false;
        state.MedusaGazeApplied = false;
        state.MedusaGazeDurationTicks = 0;
        state.VampireBatTransformTriggered = false;
        state.GnomePetrifyTriggered = false;
        state.RockGolemProjectileTriggered = false;
        state.EngineerTurretSpawnRequested = false;
        state.GigaZapperShotTriggered = false;
        state.RangedShotVelocityPx = Vector3.Zero;
        state.RangedShotOffsetPx = Vector3.Zero;
        state.VortexRiflemanShotTriggered = false;
        state.VortexRiflemanShotOriginOffsetPx = Vector3.Zero;
        state.VortexRiflemanShotVelocity0Px = Vector3.Zero;
        state.VortexRiflemanShotVelocity1Px = Vector3.Zero;
        state.VortexRiflemanShotVelocity2Px = Vector3.Zero;
        state.VortexRiflemanShotVelocity3Px = Vector3.Zero;
        state.NebulaPredictorShotTriggered = false;
        state.NebulaPredictorShotOriginOffsetPx = Vector3.Zero;
        state.NebulaPredictorShotVelocity0Px = Vector3.Zero;
        state.NebulaPredictorShotVelocity1Px = Vector3.Zero;
        state.NebulaPredictorShotVelocity2Px = Vector3.Zero;
        state.NebulaPredictorShotVelocity3Px = Vector3.Zero;
        state.TwinklePopperSpawnTriggered = false;
        state.TwinklePopperSpawnOffsetPx = Vector3.Zero;
        state.TwinklePopperSpawnVelocityPx = Vector3.Zero;
        state.StargazerShotTriggered = false;
        state.StargazerShotVelocityPx = Vector3.Zero;
        state.StargazerShotOriginOffsetPx = Vector3.Zero;
        state.PirateRangedHeavyShot = false;
        state.GoblinSummonerAirThisTick = false;
        state.GoblinSummonerSummonHoldThisTick = false;
        state.GoblinChaosBallSpawnRequested = false;
        state.GoblinShadowflameSpawnRequested = false;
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

        bool goblinSkipGravityTick = false;
        bool goblinForcedGravityTick = false;
        if (profile.HasGoblinSummoner &&
            StepAi003GoblinSummonerCustom(ref state, ctx, targetHeading,
                out goblinSkipGravityTick, out goblinForcedGravityTick))
            return state;

        // Vanilla updates ai[3] before TargetClosest/idle logic (NPC.cs 48353-48383).
        float stuckThreshold = Ai003StuckThresholdTicks(profile);
        if (!profile.SkipStuckCounter &&
            !(profile.SkipStuckWhileAttacking && state.Ai2 > 0f))
        {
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
        }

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
        else if (!(profile.HasMartianBusyAction && state.Ai2 > 0f))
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

        if (profile.HasVortexHornetQueen)
        {
            // 426 is excluded from all generic speed branches in AI_003
            // (NPC.cs 49234/50358); LunarEnemy.StepLunarAi003HornetQueenTick
            // owns its custom 4/.6/.95 movement and 60-tick attack block.
        }
        else if (profile.HasNebulaPredictor)
        {
            // 424 is excluded from AI_003 movement branches (NPC.cs
            // 49234/49828); its 1/.07/.8 movement runs inside the ranged
            // block only while ai2<=0 (LunarEnemy.StepLunarAi003PredictorTick).
        }
        else if (profile.HasTwinklePopper)
        {
            // 409 is excluded from AI_003 movement branches (NPC.cs
            // 49234/49828); its 2/.5/.8 movement runs inside the ranged
            // block only while ai2<=0
            // (LunarEnemy.StepLunarAi003TwinklePopperTick).
        }
        else if (profile.HasStardustStargazer)
        {
            // 411 is excluded from AI_003 movement branches (NPC.cs
            // 49234/49828); its 2/.5/.8 movement runs inside the ranged
            // block while ai2<=0 or ai1 outside [120,240)
            // (LunarEnemy.StepLunarAi003StargazerTick).
        }
        else if (profile.HasVampire)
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
        else if (profile.HasWalkingAntlionSteering ||
            profile.HasLarvaeAntlionSteering)
        {
            // NPC.cs 49093-49144: 508/580 Walking/GiantWalkingAntlion and 582
            // LarvaeAntlion speed-scaled steering. 3D maps velocity.X to the
            // heading-projected `along` component; Z stays lateral.
            bool larvae = profile.HasLarvaeAntlionSteering;
            float topSpeed = larvae ? 2.25f : 2.5f;
            float dragCount = larvae ? 7f : 10f;
            float absAlong = Mathf.Abs(along);
            if (larvae)
            {
                if (absAlong > 2.5f)
                {
                    topSpeed = 3f;
                    dragCount += 75f;
                }
                else if (absAlong > 2f)
                {
                    topSpeed = 2.75f;
                    dragCount += 55f;
                }
            }
            else
            {
                if (absAlong > 2.75f)
                {
                    topSpeed = 3.5f;
                    dragCount += 80f;
                }
                else if (absAlong > 2.25f)
                {
                    topSpeed = 3f;
                    dragCount += 60f;
                }
            }
            if (Mathf.Abs(state.VelocityPx.Y) < 0.5f && along < 0f)
            {
                along *= 0.95f;
                lateral *= 0.95f;
                state.VelocityPx.Y *= 0.95f;
            }
            if (Mathf.Abs(state.VelocityPx.Y) > Ai003FighterGravityPx)
                dragCount *= larvae ? 2f : 3f;
            if (along >= 0f)
            {
                along = (along * dragCount + topSpeed) / (dragCount + 1f);
            }
            else if (Mathf.Abs(ctx.HorizontalDistanceToTargetPx) > 20f &&
                Mathf.Abs(state.VelocityPx.Y) <= Ai003FighterGravityPx)
            {
                along = along * 0.99f + 0.025f;
            }
            horizontal = heading * along + lateral;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
            along = horizontal.Dot(heading);
        }
        else if (profile.HasScarecrowHop)
        {
            // NPC.cs 48875-48895: Scarecrow 305-309 replace the generic speed
            // branch with ground friction 0.85; below |0.3| px/tick they hop
            // at 7 px/tick with max-speed facing velocity, and in the air
            // steer toward facing with (v*10 + maxSpeed)/11 each tick.
            if (state.VelocityPx.Y == 0f)
            {
                along *= 0.85f;
                lateral *= 0.85f;
                if (Mathf.Abs(along) < 0.3f)
                {
                    state.VelocityPx.Y = 7f;
                    along = maxSpeed;
                    lateral = Vector3.Zero;
                    state.JumpedThisTick = true;
                }
            }
            else
            {
                along = (along * 10f + maxSpeed) / 11f;
            }
            horizontal = heading * along + lateral;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
            along = horizontal.Dot(heading);
        }
        else if (profile.HasSpinningNutcrackerSpeed)
        {
            // NPC.cs 48610-48634 (type 349): speed-6 branch with grounded 0.99
            // counter-drag before +0.07 acceleration and 0.8 floor drag >6.
            bool groundedVelocity = state.VelocityPx.Y == 0f;
            if (Mathf.Abs(along) > 6f)
            {
                if (groundedVelocity)
                {
                    along *= 0.8f;
                    lateral *= 0.8f;
                }
            }
            else if (along < 6f)
            {
                if (groundedVelocity && along < 0f)
                    along *= 0.99f;
                along = Mathf.Min(6f, along + 0.07f);
            }
            horizontal = heading * along + lateral;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
            along = horizontal.Dot(heading);
        }
        else if (profile.HasMartianEngineer)
        {
            bool groundedZeroY = state.VelocityPx.Y == 0f;
            if (state.Ai2 > 0f)
            {
                if (groundedZeroY)
                {
                    along *= 0.8f;
                    lateral *= 0.8f;
                }
            }
            else
            {
                bool overspeed =
                    along > Ai003FighterMartianEngineerMaxSpeedPx ||
                    along < -Ai003FighterMartianEngineerMaxSpeedPx;
                if (overspeed)
                {
                    if (groundedZeroY)
                    {
                        along *= Ai003FighterMartianEngineerDrag;
                        lateral *= Ai003FighterMartianEngineerDrag;
                    }
                }
                else if (along < Ai003FighterMartianEngineerMaxSpeedPx)
                {
                    along = Mathf.Min(Ai003FighterMartianEngineerMaxSpeedPx,
                        along + Ai003FighterMartianEngineerAccelPx);
                }
                if (groundedZeroY && !overspeed &&
                    lateral.LengthSquared() > 0.00000001f)
                    lateral *= Ai003FighterMartianEngineerDrag;
            }
            horizontal = heading * along + lateral;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
            along = horizontal.Dot(heading);
        }
        else if (profile.HasMartianRanged)
        {
            // Vanilla excludes 381/382 from the generic movement chain and runs
            // their 2/.5/.8 movement inside the ranged block below.
        }
        else if (profile.HasPirateRanged)
        {
            // Vanilla excludes Pirate ranged crew 214/215/216 from the generic
            // movement chain (NPC.cs 49234) and runs their speed branch inside
            // the ranged block below.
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
                profile.HasMedusa || profile.HasVortexRifleman ||
                profile.HasSolarDrakanian || profile.HasSolarDrakomire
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
                if (profile.HasLamiaSteering && state.VelocityPx.Y == 0f && along < 0f)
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

        // VortexRifleman 425 (NPC.cs 49341-49466): airborne 300px hover
        // steering, jump trigger, neighbor separation, localAI3 timer and
        // 4x Projectile 577 volley request.
        if (profile.HasVortexRifleman)
        {
            state = LunarEnemy.StepLunarAi003RiflemanTick(state, in ctx);
            heading = Normalize3Heading(state.Heading);
            if (heading.LengthSquared() < 0.000001f)
                heading = Vector3.Right;
            horizontal = Horizontal3(state.VelocityPx);
            along = horizontal.Dot(heading);
            lateral = horizontal - heading * along;
        }

        // VortexHornet 427 (NPC.cs 49467-49527): rotation, airborne hover
        // steering/neighbor separation, and jump-up trigger.
        if (profile.HasVortexHornetHover)
        {
            heading = Normalize3Heading(state.Heading);
            if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
            horizontal = Horizontal3(state.VelocityPx);
            float signedVelocityX = horizontal.Dot(heading) *
                (state.FacingSign < 0 ? -1f : 1f);
            if (state.VelocityPx.Y == 0f)
            {
                state.Ai2 = 0f;
                state.Rotation = 0f;
            }
            else
            {
                state.Rotation = signedVelocityX *
                    Ai003FighterVortexHornetRotationFactor;
            }

            if (state.VelocityPx.Y != 0f && state.Ai2 == 1f)
            {
                if (ctx.TargetValid &&
                    targetHeading.LengthSquared() > 0.000001f)
                    SetAi003Heading(ref state, targetHeading);
                heading = Normalize3Heading(state.Heading);
                if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
                horizontal = Horizontal3(state.VelocityPx);
                float hornetAlong = horizontal.Dot(heading);
                Vector3 hornetLateral = horizontal - heading * hornetAlong;
                if (ctx.VortexHornetCenterLineOfSight)
                {
                    if (hornetAlong < 0f)
                        hornetAlong *= Ai003FighterVortexHornetHorizontalDamp;
                    if (ctx.HorizontalDistanceToTargetPx >
                            Ai003FighterVortexHornetSteerDeadzonePx &&
                        hornetAlong <
                            Ai003FighterVortexHornetMaxHorizontalSpeedPx)
                        hornetAlong +=
                            Ai003FighterVortexHornetHorizontalSteerPx;
                    hornetAlong = Mathf.Clamp(hornetAlong,
                        -Ai003FighterVortexHornetMaxHorizontalSpeedPx,
                        Ai003FighterVortexHornetMaxHorizontalSpeedPx);

                    float hornetVy = state.VelocityPx.Y;
                    float dyUp = ctx.VerticalCenterDeltaPx;
                    if (dyUp > Ai003FighterVortexHornetSteerDeadzonePx &&
                        hornetVy < 0f)
                        hornetVy *= Ai003FighterVortexHornetVerticalDamp;
                    else if (dyUp < -Ai003FighterVortexHornetSteerDeadzonePx &&
                        hornetVy > 0f)
                        hornetVy *= Ai003FighterVortexHornetVerticalDamp;
                    if (dyUp > Ai003FighterVortexHornetSteerDeadzonePx &&
                        hornetVy <
                            Ai003FighterVortexHornetMaxVerticalSpeedPx)
                        hornetVy +=
                            Ai003FighterVortexHornetVerticalSteerPx;
                    else if (dyUp < -Ai003FighterVortexHornetSteerDeadzonePx &&
                        hornetVy >
                            -Ai003FighterVortexHornetMaxVerticalSpeedPx)
                        hornetVy -=
                            Ai003FighterVortexHornetVerticalSteerPx;
                    state.VelocityPx.Y = hornetVy;
                }
                horizontal = heading * hornetAlong + hornetLateral;
                state.VelocityPx.X = horizontal.X;
                state.VelocityPx.Z = horizontal.Z;

                var neighbors = ctx.VortexHornetNeighborDeltasPx;
                if (neighbors != null)
                {
                    for (int i = 0; i < neighbors.Count; i++)
                    {
                        Vector3 delta = neighbors[i];
                        Vector3 flatDelta = new(delta.X, 0f, delta.Z);
                        float separation = Mathf.Abs(flatDelta.X) +
                            Mathf.Abs(flatDelta.Z) + Mathf.Abs(delta.Y);
                        if (separation >=
                            Ai003FighterVortexHornetSeparationWidthPx)
                            continue;
                        if (flatDelta.LengthSquared() > 0.000001f)
                        {
                            Vector3 dir = flatDelta.Normalized();
                            state.VelocityPx.X -=
                                dir.X *
                                Ai003FighterVortexHornetSeparationPushPx;
                            state.VelocityPx.Z -=
                                dir.Z *
                                Ai003FighterVortexHornetSeparationPushPx;
                        }
                        else
                        {
                            state.VelocityPx.X +=
                                Ai003FighterVortexHornetSeparationPushPx;
                        }
                        if (delta.Y < 0f)
                            state.VelocityPx.Y +=
                                Ai003FighterVortexHornetSeparationPushPx;
                        else
                            state.VelocityPx.Y -=
                                Ai003FighterVortexHornetSeparationPushPx;
                    }
                }
            }
            else if (ctx.TargetValid &&
                ctx.VortexHornetCenterLineOfSight &&
                ctx.VerticalCenterDeltaPx >
                    Ai003FighterVortexHornetJumpTargetAbovePx)
            {
                state.VelocityPx.Y = Ai003FighterVortexHornetJumpUpPx;
                state.Ai2 = 1f;
                state.JumpedThisTick = true;
                // Vanilla flag=true forces the ground tile scan even though
                // velocity.Y is now upward; if no floor is under the body,
                // (!flag5 && velocity.Y < 0) zeroes the upward velocity.
                if (!grounded)
                    state.VelocityPx.Y = 0f;
            }
            heading = Normalize3Heading(state.Heading);
            if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
            horizontal = Horizontal3(state.VelocityPx);
            along = horizontal.Dot(heading);
            lateral = horizontal - heading * along;
        }

        if (profile.HasVortexHornetQueen)
        {
            state = LunarEnemy.StepLunarAi003HornetQueenTick(
                state, in ctx, justHit);
            heading = Normalize3Heading(state.Heading);
            if (heading.LengthSquared() < 0.000001f)
                heading = Vector3.Right;
            horizontal = Horizontal3(state.VelocityPx);
            along = horizontal.Dot(heading);
            lateral = horizontal - heading * along;
        }

        if (profile.HasNebulaPredictor)
        {
            state = LunarEnemy.StepLunarAi003PredictorTick(
                state, in ctx, justHit);
            heading = Normalize3Heading(state.Heading);
            if (heading.LengthSquared() < 0.000001f)
                heading = Vector3.Right;
            horizontal = Horizontal3(state.VelocityPx);
            along = horizontal.Dot(heading);
            lateral = horizontal - heading * along;
        }

        if (profile.HasTwinklePopper)
        {
            state = LunarEnemy.StepLunarAi003TwinklePopperTick(
                state, in ctx, justHit);
            heading = Normalize3Heading(state.Heading);
            if (heading.LengthSquared() < 0.000001f)
                heading = Vector3.Right;
            horizontal = Horizontal3(state.VelocityPx);
            along = horizontal.Dot(heading);
            lateral = horizontal - heading * along;
        }

        if (profile.HasStardustStargazer)
        {
            state = LunarEnemy.StepLunarAi003StargazerTick(
                state, in ctx, justHit);
            heading = Normalize3Heading(state.Heading);
            if (heading.LengthSquared() < 0.000001f)
                heading = Vector3.Right;
            horizontal = Horizontal3(state.VelocityPx);
            along = horizontal.Dot(heading);
            lateral = horizontal - heading * along;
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

        if (profile.HasCreeperRecluseShot && ctx.ExpertMode &&
            !ctx.Confused && ctx.TargetValid && ctx.CreeperRecluseCanHit)
        {
            // NPC.cs 49637-49654: Expert+ Black Recluse 163 / Jungle Creeper
            // 236 (and wall forms handled by AI_040) charge localAI[0]; justHit
            // subtracts rand(20..59) clamped 0; crossing rand(180..899) resets
            // and fires Projectile 472 at 8 px/tick toward the player center.
            state.LocalAi0 += 1f;
            if (justHit)
            {
                state.LocalAi0 -= ctx.CreeperRecluseHitRoll;
                if (state.LocalAi0 < 0f)
                    state.LocalAi0 = 0f;
            }
            if (state.LocalAi0 > ctx.CreeperRecluseAttackRoll)
            {
                state.LocalAi0 = 0f;
                Vector3 shotAxis = targetHeading;
                if (shotAxis.LengthSquared() < 0.000001f)
                    shotAxis = heading;
                if (shotAxis.LengthSquared() < 0.000001f)
                    shotAxis = Vector3.Right;
                Vector3 toTargetPx = shotAxis *
                    ctx.HorizontalDistanceToTargetPx +
                    Vector3.Up * ctx.VerticalCenterDeltaPx;
                Vector3 shotDirection = toTargetPx.LengthSquared() > 0.000001f
                    ? toTargetPx.Normalized()
                    : shotAxis;
                state.CreeperRecluseShotVelocityPx =
                    shotDirection * Ai003FighterCreeperRecluseProjectileSpeedPx;
                state.CreeperRecluseShotTriggered = true;
            }
        }

        if (profile.HasWallTransform)
        {
            // NPC.cs 49656-49683: grounded unconfused ground form with cooldown 0
            // and space+walls requests Transform(wall form), sets localAI[1]=12.
            // Because Transform changes type before line 49682, the cooldown is
            // NOT decremented on the transform tick; otherwise it decrements.
            if (!ctx.Confused && state.VelocityPx.Y == 0f &&
                state.LocalAi1 == 0f && ctx.WallTransformAvailable)
            {
                state.WallTransformRequested = true;
                state.LocalAi1 = Ai003FighterWallTransformCooldownTicks;
            }
            else if (state.LocalAi1 > 0f)
            {
                state.LocalAi1 = Mathf.Max(0f, state.LocalAi1 - 1f);
            }
        }

        if (profile.HasMartianEngineer)
        {
            // NPC.cs 49760-49808: ai[2] deploys NPC 387 at 30, caps at 60,
            // resets to -120 at 60, justHit resets to -30, cap condition when
            // Count(387) >= 4 * Count(386) clears positive timer.
            if (state.Ai2 < Ai003FighterMartianEngineerDeployLimitTicks)
                state.Ai2 += 1f;
            if (state.Ai2 > 0f && ctx.EngineerTurretCapReached)
                state.Ai2 = 0f;
            if (justHit)
                state.Ai2 = Ai003FighterMartianEngineerJustHitTicks;
            if (state.Ai2 == Ai003FighterMartianEngineerDeploySpawnTick)
                state.EngineerTurretSpawnRequested = true;
            if (state.Ai2 == Ai003FighterMartianEngineerDeployLimitTicks)
                state.Ai2 = Ai003FighterMartianEngineerDeployCooldownTicks;
        }

        if (profile.HasGigaZapper)
        {
            // NPC.cs 49810-49826: ai[2] fills to 20, justHit resets to -30,
            // firing requests Projectile 437 and picks -10/-20/-30 cooldown.
            if (state.Ai2 < Ai003FighterMartianGigaCycleTicks)
                state.Ai2 += 1f;
            if (justHit)
                state.Ai2 = Ai003FighterMartianGigaJustHitTicks;
            if (state.Ai2 == Ai003FighterMartianGigaCycleTicks)
            {
                int roll = Mathf.Clamp(ctx.GigaZapperCooldownRoll, 0, 2);
                state.Ai2 = Ai003FighterMartianGigaBaseCooldownTicks +
                    roll * Ai003FighterMartianGigaCooldownStepTicks;
                state.GigaZapperShotTriggered = true;
            }
        }

        if (profile.HasPirateRanged)
        {
            // NPC.cs 49828-50427: Pirate Deadeye 214 / Crossbower 215 /
            // Captain 216 ranged branch. Attack timer/decrement, justHit reset,
            // cycle 50/90 or Captain 9 normal -> 180-20*burst min60 heavy after
            // localAI2>=20, fire at cycle/2 with speed 10/14/9/15, lead/jitter,
            // projectile 180/82/240 and 214 extra 1.5x spawn offset, ai2 1..5
            // direction code, drawing x*0.9, start-attack 10/.1 lead +-40 with
            // range 500/650/700 and x*0.5, then ai2<=0 movement branch.
            int ptype = profile.PirateRangedTypeId;
            if (state.Ai1 > 0f) state.Ai1 -= 1f;
            bool flag20 = false;
            if (justHit)
            {
                flag20 = state.Ai2 > 0f;
                state.Ai1 = 30f;
                state.Ai2 = 0f;
            }
            int cycle = 70;
            bool flag21 = false;
            if (ptype == 214) cycle = 50;
            else if (ptype == 215) cycle = 90;
            else if (ptype == 216)
            {
                if (state.LocalAi2 >= 20f)
                {
                    flag21 = true;
                    if (flag20) state.LocalAi3 += 1f;
                    int burst = (int)state.LocalAi3;
                    cycle = Mathf.Max(60, 180 - burst * 20);
                }
                else
                {
                    cycle = 9;
                }
            }
            int fireTick = cycle / 2;
            Vector3 rangeAxis = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading : heading;
            if (rangeAxis.LengthSquared() < 0.000001f) rangeAxis = Vector3.Right;
            Vector3 toTargetPx = rangeAxis * ctx.HorizontalDistanceToTargetPx +
                Vector3.Up * ctx.VerticalCenterDeltaPx;
            float dx = toTargetPx.Dot(rangeAxis);
            float dyScreen = -toTargetPx.Y;
            if (state.Ai2 > 0f)
            {
                if (ctx.TargetValid && targetHeading.LengthSquared() > 0.000001f)
                {
                    SetAi003Heading(ref state, targetHeading);
                    heading = Normalize3Heading(state.Heading);
                }
                if (state.Ai1 == fireTick)
                {
                    if (ptype == 216) state.LocalAi2 += 1f;
                    float speed = 11f;
                    if (ptype == 214) speed = 10f;
                    else if (ptype == 215) speed = 14f;
                    else if (ptype == 216) speed = flag21 ? 15f : 9f;
                    float lead;
                    if (ptype == 215) lead = Mathf.Abs(dx) * 0.08f;
                    else if (ptype == 214 || (ptype == 216 && !flag21)) lead = 0f;
                    else lead = Mathf.Abs(dx) * 0.1f;
                    float fx = dx + ctx.PirateFireJitterXPx;
                    float fyScreen = dyScreen - lead + ctx.PirateFireJitterYScreenPx;
                    float len = Mathf.Sqrt(fx * fx + fyScreen * fyScreen);
                    Vector3 velPx;
                    if (len > 0.000001f)
                    {
                        velPx = rangeAxis * (fx / len * speed) +
                            Vector3.Up * (-(fyScreen / len * speed));
                    }
                    else
                    {
                        velPx = rangeAxis * speed;
                    }
                    state.RangedShotVelocityPx = velPx;
                    state.RangedShotOffsetPx = velPx * (ptype == 214 ? 2.5f : 1f);
                    state.ShotTriggered = true;
                    state.PirateRangedHeavyShot = ptype == 216 && flag21;
                    state.Ai2 = Ai003FighterMartianRangedDirectionCode(fx, fyScreen);
                }
                if (state.VelocityPx.Y != 0f || state.Ai1 <= 0f)
                {
                    state.Ai2 = 0f;
                    state.Ai1 = 0f;
                }
                else
                {
                    Vector3 drawSlowed = Horizontal3(state.VelocityPx) * 0.9f;
                    state.VelocityPx.X = drawSlowed.X;
                    state.VelocityPx.Z = drawSlowed.Z;
                }
            }
            if (state.Ai2 <= 0f && state.VelocityPx.Y == 0f &&
                state.Ai1 <= 0f && ctx.TargetValid && !ctx.PirateTargetHidden &&
                ctx.AttackLineOfSight)
            {
                float leadStart = Mathf.Abs(dx) * 0.1f;
                float ax = dx + ctx.PirateStartJitterXPx;
                float ayScreen = dyScreen - leadStart + ctx.PirateStartJitterYScreenPx;
                float aimDistance = Mathf.Sqrt(ax * ax + ayScreen * ayScreen);
                float maxRange = ptype == 214 ? 500f : ptype == 215 ? 650f : 700f;
                if (aimDistance < maxRange)
                {
                    Vector3 slowed = Horizontal3(state.VelocityPx) * 0.5f;
                    state.VelocityPx.X = slowed.X;
                    state.VelocityPx.Z = slowed.Z;
                    state.Ai2 = Ai003FighterMartianRangedDirectionCode(ax, ayScreen);
                    state.Ai1 = cycle;
                }
            }
            if (state.Ai2 <= 0f)
            {
                heading = Normalize3Heading(state.Heading);
                if (heading.LengthSquared() < 0.000001f) heading = rangeAxis;
                horizontal = Horizontal3(state.VelocityPx);
                along = horizontal.Dot(heading);
                lateral = horizontal - heading * along;
                bool overSpeed = along > maxSpeed || along < -maxSpeed;
                if (overSpeed)
                {
                    if (state.VelocityPx.Y == 0f)
                    {
                        along *= drag;
                        lateral *= drag;
                    }
                }
                else if (along < maxSpeed)
                {
                    along = Mathf.Min(maxSpeed, along + accel);
                }
                if (state.VelocityPx.Y == 0f && !overSpeed &&
                    lateral.LengthSquared() > 0.00000001f)
                    lateral *= drag;
                horizontal = heading * along + lateral;
                state.VelocityPx.X = horizontal.X;
                state.VelocityPx.Z = horizontal.Z;
                along = horizontal.Dot(heading);
            }
        }

        if (profile.HasMartianRanged)
        {
            // NPC.cs 49828-50427: Martian ranged branch. 381/382 use 80/40
            // cycle, 2/.5/.8 and 300 px close LOS; 520 uses 15/7 cycle,
            // 4/1/.7, 400 px close LOS, 8 px/tick, +35 px muzzle, double
            // jitter/scale and localAI2/3 aim timer.
            if (state.Ai1 > 0f)
                state.Ai1 -= 1f;
            if (justHit)
            {
                state.Ai1 = Ai003FighterMartianRangedJustHitTicks;
                state.Ai2 = 0f;
            }
            Vector3 rangeAxis = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : heading;
            if (rangeAxis.LengthSquared() < 0.000001f)
                rangeAxis = Vector3.Right;
            Vector3 toTargetPx = rangeAxis * ctx.HorizontalDistanceToTargetPx +
                Vector3.Up * ctx.VerticalCenterDeltaPx;
            float dx = toTargetPx.Dot(rangeAxis);
            float dyScreen = -toTargetPx.Y;
            Vector3 muzzleTargetPx = toTargetPx -
                Vector3.Up * profile.MartianRangedMuzzleUpPx;
            float muzzleDx = muzzleTargetPx.Dot(rangeAxis);
            float muzzleDyScreen = -muzzleTargetPx.Y;
            if (state.Ai2 > 0f)
            {
                if (ctx.TargetValid &&
                    targetHeading.LengthSquared() > 0.000001f)
                {
                    SetAi003Heading(ref state, targetHeading);
                    heading = Normalize3Heading(state.Heading);
                }
                if (state.Ai1 == profile.MartianRangedFireTick)
                {
                    // NPC.cs 50048-50123: special jitter/scale replaces the
                    // generic 10% lead. 520 adds a second rand(-100,101)*0.6
                    // and rand(85,116)*0.015 scale pass.
                    // NPC.cs 49992-50043: fire aim starts at the caster
                    // point (381/382 center +6 px screen-down; 520 base.Top
                    // +20 px = center 35 px screen-up), not the center.
                    float fx = muzzleDx + ctx.MartianAimFireJitterXPx *
                        Ai003FighterMartianRangedFireJitterScale;
                    float fy = muzzleDyScreen + ctx.MartianAimFireJitterYPx *
                        Ai003FighterMartianRangedFireJitterScale;
                    fx *= ctx.MartianAimFireScaleXPercent *
                        Ai003FighterMartianRangedFireScaleFactor;
                    fy *= ctx.MartianAimFireScaleYPercent *
                        Ai003FighterMartianRangedFireScaleFactor;
                    if (profile.MartianRangedDoubleJitter)
                    {
                        fx += ctx.MartianAimFireJitter2XPx *
                            Ai003FighterMartianRangedFireJitter2Scale;
                        fy += ctx.MartianAimFireJitter2YPx *
                            Ai003FighterMartianRangedFireJitter2Scale;
                        fx *= ctx.MartianAimFireScale2XPercent *
                            Ai003FighterMartianRangedFireScale2Factor;
                        fy *= ctx.MartianAimFireScale2YPercent *
                            Ai003FighterMartianRangedFireScale2Factor;
                    }
                    float length = Mathf.Sqrt(fx * fx + fy * fy);
                    float speed = profile.MartianRangedFireSpeedPx;
                    Vector3 velocityPx;
                    if (length > 0.000001f)
                    {
                        float vx = fx / length * speed;
                        float vyScreen = fy / length * speed;
                        velocityPx = rangeAxis * vx +
                            Vector3.Up * -vyScreen;
                    }
                    else
                    {
                        velocityPx = rangeAxis * speed;
                    }
                    state.RangedShotVelocityPx = velocityPx;
                    state.RangedShotOffsetPx = Vector3.Up *
                        profile.MartianRangedMuzzleUpPx + velocityPx;
                    state.ShotTriggered = true;
                    state.Ai2 = Ai003FighterMartianRangedDirectionCode(fx, fy);
                }
                if (state.VelocityPx.Y != 0f || state.Ai1 <= 0f)
                {
                    state.Ai2 = 0f;
                    state.Ai1 = 0f;
                }
                // NPC.cs 50286: flag17 (381/382/520, num160 == -1) skips the
                // x0.9 attack draw-dampening branch entirely.
            }
            if (state.Ai2 <= 0f && state.VelocityPx.Y == 0f &&
                state.Ai1 <= 0f && ctx.TargetValid &&
                ctx.MartianAttackLineOfSight)
            {
                // NPC.cs 50303-50355: start attack uses 10% horizontal lead
                // and generic +-40 jitter, unlike the fire-time special jitter.
                float lead = Mathf.Abs(dx) * 0.1f;
                float ax = dx + ctx.MartianAimStartJitterXPx;
                float ay = dyScreen - lead + ctx.MartianAimStartJitterYPx;
                float aimDistance = Mathf.Sqrt(ax * ax + ay * ay);
                if (aimDistance < Ai003FighterMartianRangedMaxRangePx)
                {
                    Vector3 slowed = Horizontal3(state.VelocityPx) * 0.5f;
                    state.VelocityPx.X = slowed.X;
                    state.VelocityPx.Z = slowed.Z;
                    state.Ai2 = Ai003FighterMartianRangedDirectionCode(ax, ay);
                    state.Ai1 = profile.MartianRangedCycleTicks;
                }
            }

            bool closeLineOfSight =
                ctx.TargetCenterDistancePx <
                    profile.MartianRangedCloseRangePx &&
                ctx.MartianCloseLineOfSight;
            if (closeLineOfSight)
                state.Ai3 = 0f;
            heading = Normalize3Heading(state.Heading);
            if (heading.LengthSquared() < 0.000001f)
                heading = rangeAxis;
            horizontal = Horizontal3(state.VelocityPx);
            along = horizontal.Dot(heading);
            lateral = horizontal - heading * along;
            bool rangedOverspeed =
                along > maxSpeed || along < -maxSpeed ||
                closeLineOfSight;
            if (rangedOverspeed)
            {
                if (state.VelocityPx.Y == 0f)
                {
                    along *= drag;
                    lateral *= drag;
                }
            }
            else if (along < maxSpeed)
            {
                along = Mathf.Min(maxSpeed, along + accel);
            }
            if (state.VelocityPx.Y == 0f && !rangedOverspeed &&
                lateral.LengthSquared() > 0.00000001f)
                lateral *= drag;
            horizontal = heading * along + lateral;
            state.VelocityPx.X = horizontal.X;
            state.VelocityPx.Z = horizontal.Z;
            along = horizontal.Dot(heading);

            if (profile.HasMartianWalkerAim)
            {
                // NPC.cs 50420-50426: every 6 ticks store the angle from
                // base.Top + (0,20) (self center +35 px Godot Y) to the player.
                state.WalkerAimTimer += 1f;
                if (state.WalkerAimTimer >=
                    Ai003FighterMartianWalkerAimIntervalTicks)
                {
                    state.WalkerAimTimer = 0f;
                    if (ctx.TargetValid)
                        state.WalkerAimAngle = Mathf.Atan2(
                            muzzleDyScreen, muzzleDx);
                }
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

                bool vortexHornetHovering =
                    (profile.HasVortexHornetHover ||
                        profile.HasVortexRifleman) &&
                    state.Ai2 == 1f;
                // NPC.cs 59318-59322 flips 411's spriteDirection to
                // -direction while ai1 is in [120,240); wall/step jumps in
                // NPC.cs 50656 test velocity against spriteDirection instead
                // of direction, so sprinting during that window only jumps
                // while moving opposite the target direction.
                bool stargazerBackwardFacing =
                    profile.HasStardustStargazer &&
                    state.Ai1 >= Ai003FighterStargazerAttackWindowStartTicks &&
                    state.Ai1 < Ai003FighterStargazerAttackWindowEndTicks;
                bool movingForward = !profile.NoJump &&
                    !vortexHornetHovering &&
                    (stargazerBackwardFacing
                        ? along < -0.0001f
                        : along > 0.0001f);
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
                if (!profile.NoJump && profile.CanLunge &&
                    state.VelocityPx.Y == 0f &&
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

                // NPC.cs 50742-50783: Gray Grunt 385 / Gigazapper 389 jump
                // when moving forward at >=1 px/tick within 100x50 px of the
                // player: horizontal x2 capped at 3, upward 4 px/tick.
                if (!profile.NoJump && profile.HasMartianCloseJump &&
                    state.VelocityPx.Y == 0f &&
                    Mathf.Abs(ctx.HorizontalDistanceToTargetPx) <
                        Ai003FighterMartianCloseJumpRangeXPx &&
                    Mathf.Abs(ctx.VerticalCenterDeltaPx) <
                        Ai003FighterMartianCloseJumpRangeYPx &&
                    along >= 1f)
                {
                    along = Mathf.Min(
                        Ai003FighterMartianCloseJumpMaxSpeedPx, along * 2f);
                    horizontal = heading * along + lateral;
                    state.VelocityPx.X = horizontal.X;
                    state.VelocityPx.Z = horizontal.Z;
                    state.VelocityPx.Y = Ai003FighterMartianCloseJumpUpPx;
                    state.JumpedThisTick = true;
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
        float appliedGravity = Ai003FighterGravityPx;
        float maxFall = Ai003FighterMaxFallPx;
        if (profile.HasVortexHornetQueen)
        {
            // UpdateNPC_UpdateGravity type 426 branch (gravity .1, maxFall 3).
            appliedGravity = Ai003FighterVortexHornetQueenGravityPx;
            maxFall = Ai003FighterVortexHornetQueenMaxFallPx;
        }
        else if (profile.HasVortexRifleman && state.Ai2 == 1f)
        {
            // UpdateNPC_UpdateGravity type 425 ai2==1 branch (.1, maxFall 10).
            appliedGravity = Ai003FighterVortexRiflemanGravityPx;
        }
        else if (profile.HasVortexHornetHover && state.Ai2 == 1f)
        {
            // UpdateNPC_UpdateGravity type 427 ai2==1 branch.
            appliedGravity = Ai003FighterVortexHornetHoverGravityPx;
            maxFall = Ai003FighterVortexHornetHoverMaxFallPx;
        }
        if (!goblinSkipGravityTick)
        {
            if (!grounded || state.JumpedThisTick || goblinForcedGravityTick)
            {
                state.VelocityPx.Y -= appliedGravity;
                if (state.VelocityPx.Y < -maxFall)
                    state.VelocityPx.Y = -maxFall;
            }
            else
            {
                state.VelocityPx.Y = 0f;
            }
        }

        state.Heading = Normalize3Heading(state.Heading);
        if (state.Heading.LengthSquared() < 0.000001f)
            state.Heading = Vector3.Right;
        if (Mathf.Abs(state.Heading.X) > 0.0001f)
            state.FacingSign = state.Heading.X < 0f ? -1 : 1;
        return state;
    }

    /// <summary>
    /// Vanilla AI_003_Fighters type 471 Goblin Summoner custom block
    /// (NPC.cs 47840-48031). Returns true when the tick must stop before the
    /// generic AI_003 stuck/target/movement/jump/gravity core (air return
    /// states and the ai[3]==1 summon hold). The -4 descend branch falls
    /// through to generic movement with noGravity/noTileCollide this tick.
    /// </summary>
    private static bool StepAi003GoblinSummonerCustom(
        ref Ai003FighterState state, in Ai003FighterContext ctx,
        Vector3 targetHeading, out bool skipGravityTick,
        out bool forcedGravityTick)
    {
        skipGravityTick = false;
        forcedGravityTick = false;
        float entryAi3 = state.Ai3;
        bool entryAir = entryAi3 < 0f;
        if (entryAir)
        {
            skipGravityTick = true;
            state.LocalAi3 += 1f;
            if (state.LocalAi3 > (float)ctx.GoblinChaosBallRoll)
            {
                state.LocalAi3 = 0f;
                state.GoblinChaosBallSpawnRequested = true;
            }
            state.Rotation = state.VelocityPx.X * 0.1f;
            if (state.VelocityPx.X < 0f)
                state.FacingSign = -1;
            else if (state.VelocityPx.X > 0f)
                state.FacingSign = 1;
            Vector3 airHeading = Normalize3Heading(state.VelocityPx);
            if (airHeading.LengthSquared() > 0.000001f)
                state.Heading = airHeading;
        }

        if (entryAi3 == -1f)
        {
            Vector3 delta = targetHeading * ctx.HorizontalDistanceToTargetPx +
                Vector3.Up * ctx.VerticalCenterDeltaPx;
            float distancePx = delta.Length();
            float speedPx = Ai003FighterGoblinSummonerHomingBaseSpeedPx +
                distancePx / Ai003FighterGoblinSummonerHomingDistanceDivisorPx;
            Vector3 desired = distancePx > 0.0001f
                ? delta / distancePx * speedPx
                : Vector3.Zero;
            state.VelocityPx = (state.VelocityPx * 39f + desired) / 40f;
            if (ctx.TargetValid && targetHeading.LengthSquared() > 0.000001f)
            {
                state.Heading = targetHeading;
                state.FacingSign = targetHeading.X < 0f ? -1 : 1;
            }
            if (ctx.TargetValid && distancePx <
                    Ai003FighterGoblinSummonerHomingLandingRangePx &&
                !ctx.GoblinBodyOverlapsSolid)
            {
                state.Ai3 = 0f;
                state.Ai2 = 0f;
            }
            state.GoblinSummonerAirThisTick = true;
            state.DespawnEncouraged = false;
            return true;
        }
        if (entryAi3 == -2f)
        {
            state.VelocityPx.Y += Ai003FighterGoblinSummonerAscendAccelPx;
            if (state.VelocityPx.Y > Ai003FighterGoblinSummonerAscendMaxSpeedPx)
                state.VelocityPx.Y = Ai003FighterGoblinSummonerAscendMaxSpeedPx;
            if (ctx.TargetValid && ctx.VerticalCenterDeltaPx <
                    -Ai003FighterGoblinSummonerDescendTriggerBelowPx)
            {
                state.Ai3 = -3f;
                Vector3 dashHeading = targetHeading.LengthSquared() > 0.000001f
                    ? targetHeading
                    : Normalize3Heading(state.Heading);
                if (dashHeading.LengthSquared() < 0.000001f)
                    dashHeading = Vector3.Right;
                state.Heading = dashHeading;
                state.Ai2 = dashHeading.X < 0f ? -1f : 1f;
            }
            state.VelocityPx.X *= Ai003FighterGoblinSummonerAscendHorizontalDrag;
            state.VelocityPx.Z *= Ai003FighterGoblinSummonerAscendHorizontalDrag;
            state.GoblinSummonerAirThisTick = true;
            state.DespawnEncouraged = false;
            return true;
        }
        if (entryAi3 == -3f)
        {
            state.VelocityPx.Y *= Ai003FighterGoblinSummonerDashVerticalDrag;
            Vector3 dashDir = Normalize3Heading(state.Heading);
            if (dashDir.LengthSquared() < 0.000001f)
                dashDir = Vector3.Right;
            float along = Horizontal3(state.VelocityPx).Dot(dashDir) +
                Ai003FighterGoblinSummonerDashAccelPx;
            if (along > Ai003FighterGoblinSummonerDashMaxSpeedPx)
                along = Ai003FighterGoblinSummonerDashMaxSpeedPx;
            else if (along < -Ai003FighterGoblinSummonerDashMaxSpeedPx)
                along = -Ai003FighterGoblinSummonerDashMaxSpeedPx;
            state.VelocityPx.X = dashDir.X * along;
            state.VelocityPx.Z = dashDir.Z * along;
            float targetAlong = (targetHeading * ctx.HorizontalDistanceToTargetPx).Dot(dashDir);
            if (targetAlong < -Ai003FighterGoblinSummonerDashTurnBehindPx)
            {
                state.Ai3 = -4f;
                state.Ai2 = 0f;
            }
            else if (Mathf.Abs(targetAlong) >
                Ai003FighterGoblinSummonerDashHomingRangePx)
            {
                state.Ai3 = -1f;
                state.Ai2 = 0f;
            }
            state.GoblinSummonerAirThisTick = true;
            state.DespawnEncouraged = false;
            return true;
        }
        if (entryAi3 == -4f)
        {
            state.Ai2 += 1f;
            state.VelocityPx.Y -= Ai003FighterGoblinSummonerDescendAccelPx;
            if (state.VelocityPx.Length() > Ai003FighterGoblinSummonerDescendSpeedLimitPx)
                state.VelocityPx *= Ai003FighterGoblinSummonerDescendSpeedDrag;
            if (ctx.GoblinLandingFloorSolid && !ctx.GoblinBodyOverlapsSolid)
            {
                state.Ai3 = 0f;
                state.Ai2 = 0f;
            }
            else if (state.Ai2 > Ai003FighterGoblinSummonerDescendMaxTicks ||
                ctx.VerticalCenterDeltaPx >
                    Ai003FighterGoblinSummonerDescendBelowTargetPx)
            {
                state.Ai3 = -1f;
                state.Ai2 = 0f;
            }
            state.GoblinSummonerAirThisTick = true;
            skipGravityTick = true;
            if (!ctx.TargetValid)
                state.DespawnEncouraged = true;
            // Vanilla -4 does not return; continue through generic movement
            // with noGravity/noTileCollide for this entry tick.
            return false;
        }

        if (state.Ai3 == 1f)
        {
            Vector3 summonHorizontal = Horizontal3(state.VelocityPx) *
                Ai003FighterGoblinSummonerSummonHorizontalDrag;
            state.VelocityPx.X = summonHorizontal.X;
            state.VelocityPx.Z = summonHorizontal.Z;
            state.Ai2 += 1f;
            if (state.Ai2 == Ai003FighterGoblinSummonerSummonApparitionTick)
                state.GoblinShadowflameSpawnRequested = true;
            else if (state.Ai2 >= Ai003FighterGoblinSummonerSummonEndTick)
            {
                state.Ai3 = -2f;
                state.Ai2 = 0f;
            }
            state.GoblinSummonerSummonHoldThisTick = true;
            state.DespawnEncouraged = false;
            return true;
        }

        state.Ai2 += 1f;
        if (state.VelocityPx.Y == 0f &&
            ctx.GoblinApparitionCount <
                Ai003FighterGoblinSummonerMaxApparitions)
        {
            if (state.Ai2 >= Ai003FighterGoblinSummonerSummonStartTicks)
            {
                state.Ai2 = 0f;
                state.Ai3 = 1f;
            }
        }
        else
        {
            if (ctx.GoblinApparitionCount >=
                Ai003FighterGoblinSummonerMaxApparitions)
                state.Ai2 += 1f;
            if (state.Ai2 >= Ai003FighterGoblinSummonerOverflowTicks)
            {
                state.Ai2 = 0f;
                state.Ai3 = -2f;
                state.VelocityPx.Y += Ai003FighterGoblinSummonerAirLauncherUpPx;
                forcedGravityTick = true;
            }
        }
        if (ctx.TargetValid && ctx.TargetCenterDistancePx >
            Ai003FighterGoblinSummonerAirChaseRangePx)
        {
            state.Ai3 = -1f;
            state.Ai2 = 0f;
        }
        if (!ctx.TargetValid)
            state.DespawnEncouraged = true;
        return false;
    }

    private static int Ai003FighterMartianRangedDirectionCode(
        float horizontal, float screenDown)
    {
        float absX = Mathf.Abs(horizontal);
        float absY = Mathf.Abs(screenDown);
        if (absY > absX * 2f)
            return screenDown > 0f ? 1 : 5;
        if (absX > absY * 2f)
            return 3;
        return screenDown > 0f ? 2 : 4;
    }
}
