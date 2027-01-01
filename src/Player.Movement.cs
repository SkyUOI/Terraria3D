using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla Terraria 1.4.6.2 player locomotion: Player.Update / Player.HorizontalMovement /
/// Player.JumpMovement with 16 px = 0.5 world units and 60 fixed physics ticks.
/// Jumping is a held-tick counter (jumpHeight 15 ticks, jumpSpeed 5.01 px/tick) that resets
/// vertical velocity each held tick, plus one gravity step, matching vanilla per-tick arcs.
/// </summary>
public partial class Player
{
    private int _jumpTicksRemaining;

    /// <summary>Sum of positive buff SpeedMultiplier values (Swiftness/WellFed; vanilla moveSpeed).</summary>
    public float PositiveBuffSpeedBonus
    {
        get
        {
            float bonus = 0f;
            foreach (var buff in Buffs.ActiveBuffs)
            {
                var effects = buff.Data.Effects;
                if (effects != null && effects.SpeedMultiplier > 0f)
                    bonus += effects.SpeedMultiplier;
            }
            return bonus;
        }
    }

    /// <summary>Vanilla Player.moveSpeed positive portion: 1 + equipment% + buff%.</summary>
    public float PositiveMoveSpeedBonus => Equipment.TotalSpeedBonus + PositiveBuffSpeedBonus;

    /// <summary>
    /// Vanilla Player.strongestMoveSpeedDebuff: Slow 0.5, Chilled 0.75, Burning 0.5,
    /// Dazed 1/3, Brand guard (shieldRaised) 1/3; the strongest debuff wins instead of
    /// stacking additively with buffs.
    /// </summary>
    public float StrongestMoveSpeedDebuff
    {
        get
        {
            float debuff = 1f;
            if (HasBuff("Slow")) debuff = Mathf.Min(debuff, 0.5f);
            if (HasBuff("Chilled")) debuff = Mathf.Min(debuff, 0.75f);
            if (HasBuff("Burning")) debuff = Mathf.Min(debuff, 0.5f);
            if (HasBuff("Dazed")) debuff = Mathf.Min(debuff, 1f / 3f);
            if (ShieldRaised) debuff = Mathf.Min(debuff, 1f / 3f);
            return debuff;
        }
    }

    /// <summary>Vanilla moveSpeed multiplier applied to runAcceleration and maxRunSpeed.</summary>
    public float MoveSpeedMultiplier =>
        (1f + PositiveMoveSpeedBonus) * StrongestMoveSpeedDebuff *
        (SelectedItemIsPsychoKnife ? PsychoStealthMoveSpeedMultiplier : 1f);

    /// <summary>Vanilla Player.CCed: Stoned, Frozen or Webbed disables movement input and jumping.</summary>
    public bool IsIncapacitated => HasBuff("Stoned") || HasBuff("Frozen") || HasBuff("Webbed");

    /// <summary>Horizontal move intent sampled at the start of the last Move tick (auto-door direction).</summary>
    public Vector3 LastMoveDirection { get; private set; }

    private void Move(double delta)
    {
        float dt = (float)delta;
        bool movementBlocked = _mainGameUi.BlocksMovement || IsIncapacitated;
        if (IsSitting)
        {
            _ropeClimbing = false;
            UpdateSitting(dt);
            if (IsSitting) return;
        }
        var fluid = _main?.FluidSystem?.ProcessPlayerFluid(this, dt) ?? FluidType.None;
        bool inFluid = fluid != FluidType.None;
        RefreshCelestialAccessoryState(fluid);
        bool mermanActive = MermanActive;
        OnLiquidSurface = false;
        SurfaceLiquidType = FluidType.None;

        // Read movement intent early (needed by grapple, minecart rails and mount physics).
        Vector2 inputDir = movementBlocked ? Vector2.Zero : Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        Vector3 direction = (Transform.Basis * new Vector3(inputDir.X, 0, inputDir.Y)).Normalized();
        if (Buffs.HasBuff("Confused")) direction = -direction;
        LastMoveDirection = new Vector3(direction.X, 0f, direction.Z);
        bool jumpHeld = !movementBlocked && Input.IsActionPressed("jump");
        bool jumpPressed = !movementBlocked && Input.IsActionJustPressed("jump");
        bool holdingDown = !movementBlocked && Input.IsActionPressed("move_back");
        bool holdingUp = !movementBlocked && Input.IsActionPressed("move_forward");
        bool autoJumpActive = BootAutoJumpActive || ClimbingAutoJumpActive;

        // While latched to one or more grappling hooks, Space releases them; otherwise the
        // averaged anchor pull (vanilla Player.GetGrapplingForces + GrappleMovement) moves us.
        if (SpecialEquip?.IsGrappling == true)
        {
            _wallSliding = false;
            _jumpTicksRemaining = 0;
            if (jumpPressed)
            {
                SpecialEquip.ReleaseHook();
                Velocity = new Vector3(Velocity.X, JumpVelocity * 0.85f, Velocity.Z);
            }
            else
            {
                SpecialEquip.ApplyGrappleVelocity(this, direction, dt);
            }
            _ropeClimbing = false;
            MoveAndSlide();
            ClampToWorldBounds();
            return;
        }

        Vector3 velocity = Velocity;
        bool hoverMount = SpecialEquip?.IsHoverMount == true;
        bool flightMount = SpecialEquip?.IsPoweredFlightMount == true;
        bool specialFlight = hoverMount || flightMount;
        bool ufoMount = SpecialEquip?.IsUfoMount == true;
        bool shipMount = specialFlight;

        // Minecart rails auto-magnet snap, centerline alignment, acceleration and boosters.
        bool wasOnTrack = SpecialEquip?.IsOnMinecartTrack == true;
        bool trackRiding = false;
        bool trackHandled = false;
        if (SpecialEquip != null && SpecialEquip.IsMounted)
        {
            bool followUp = !movementBlocked && Input.IsActionPressed("move_forward");
            if (SpecialEquip.UpdateMinecartTrackPhysics(this, dt, direction, jumpPressed,
                    ref velocity, holdingDown, followUp))
            {
                trackRiding = true;
                trackHandled = true;
            }
            else if (wasOnTrack && (SpecialEquip.TrackJumpedOffThisTick ||
                SpecialEquip.TrackRampLaunchedThisTick))
            {
                trackHandled = true;
            }
        }

        // Gravitation buff (buff 18, gravControl) and Gravity Globe (1131, gravControl2):
        // fresh Up key press (reverse_gravity, arrow Up) flips gravity while not mounted
        // (vanilla flag18 = !mount.Active); losing control resets gravDir to +1.
        bool gravControl = Buffs.HasBuff("Gravitation");
        bool gravControl2 = Equipment.HasAccessory("GravityGlobe");
        bool gravityControlMountBlocked = ufoMount || shipMount || trackRiding ||
            SpecialEquip?.IsMounted == true;
        if (!(gravControl || gravControl2) || gravityControlMountBlocked)
            ResetGravityFlipIfNeeded();
        else if (!movementBlocked && Input.IsActionJustPressed("reverse_gravity"))
            ToggleGravityFlip();

        // Water Walking buff (buff 15) / Water Walking Boots / Lava Waders / Terraspark Boots:
        // stand on the top surface of liquids (vanilla Collision.WaterCollision with waterWalk or
        // waterWalk2; waterWalk2 boots exclude lava) unless holding DOWN (move_back) to enter.
        bool onLiquidSurface = false;
        FluidType surfaceFluid = FluidType.None;
        bool waterWalking = WaterWalkingActive && !specialFlight && !trackRiding;
        if (waterWalking && !holdingDown && !inFluid && _main?.FluidSystem != null)
        {
            float feetOffset = GetFeetOffsetY();
            float feetY = GlobalPosition.Y - feetOffset;
            float nextFeetY = feetY + velocity.Y * dt;
            if (_main.FluidSystem.TryGetWaterWalkingSurface(GlobalPosition, feetY, nextFeetY, 0.4f,
                out float surfaceY, out FluidType surfaceType, SupportsLavaWalkingSurface))
            {
                onLiquidSurface = true;
                surfaceFluid = surfaceType;
                GlobalPosition = new Vector3(GlobalPosition.X, surfaceY + feetOffset, GlobalPosition.Z);
                if (velocity.Y < 0f) velocity.Y = 0f;
            }
        }
        OnLiquidSurface = onLiquidSurface;
        SurfaceLiquidType = surfaceFluid;
        bool onFloor = IsOnFloor() || onLiquidSurface || trackRiding;
        float gravitySign = GravityDirection;
        _wingFlightActive = false;

        bool specialRopeMovement = trackHandled || specialFlight || SpecialEquip?.IsMounted == true;
        if (UpdateRopeClimbing(dt, inputDir, jumpHeld, jumpPressed,
                _mainGameUi.BlocksMovement, specialRopeMovement))
        {
            _jumpTicksRemaining = 0;
            MoveAndSlide();
            ClampToWorldBounds();
            return;
        }

        // Vanilla Player.Update liquid gravity/jump setup and WetCollision movement multiplier.
        bool ignoreWater = Buffs.HasBuff("Flipper");
        var fluidJump = PlayerMovementRules.ToWorld(
            PlayerMovementRules.ForFluid(fluid, ignoreWater, mermanActive));
        float fluidMoveScale = fluidJump.MoveScale;
        float gravityWorld = fluidJump.Gravity;
        float maxFallWorld = fluidJump.MaxFall;
        float jumpSpeedWorld = fluidJump.JumpSpeed;
        int jumpHeightTicks = fluidJump.JumpHeightTicks;
        // Vanilla UpdateJumpHeight starts with jumpBoost (Shiny Red Balloon / Balloon Pufferfish)
        // before Werewolf and jumpSpeedBoost additions.
        if (BootJumpBoostActive)
        {
            jumpHeightTicks = Math.Max(jumpHeightTicks, PlayerMovementRules.JumpBoostMinHeightTicks);
            jumpSpeedWorld = Math.Max(jumpSpeedWorld,
                PlayerMovementRules.PxPerTickToWorld(
                    PlayerMovementRules.JumpBoostMinJumpSpeedPxPerTick) * fluidMoveScale);
        }
        if (WerewolfActive)
        {
            jumpHeightTicks += PlayerMovementRules.WerewolfJumpHeightBonusTicks;
            jumpSpeedWorld += PlayerMovementRules.PxPerTickToWorld(
                PlayerMovementRules.WerewolfJumpSpeedBonusPxPerTick) * fluidMoveScale;
        }
        // Vanilla UpdateJumpHeight jumpSpeed += jumpSpeedBoost (AmphibianBoots/FrogLeg/FrogGear +1.6, Soaring Insignia +1.8).
        float bootJumpBoostPx = EffectiveJumpSpeedBoostPx;
        if (bootJumpBoostPx > 0f)
            jumpSpeedWorld += PlayerMovementRules.PxPerTickToWorld(bootJumpBoostPx) * fluidMoveScale;
        float mountJumpScale = SpecialEquip?.IsMounted == true ? SpecialEquip.MountJumpScale : 1f;
        float currentJumpSpeed = jumpSpeedWorld * mountJumpScale;

        if (trackHandled)
        {
            // Rail physics owns vertical position; jumping off keeps the launch velocity.
            _wasAirborne = false;
            _wallSliding = false;
            _canDoubleJump = false;
            _jumpTicksRemaining = 0;
            _fallStartY = GlobalPosition.Y;
            if (trackRiding) velocity.Y = 0f;
        }
        else if (hoverMount)
        {
            // Bee / UFO / Witch Broom hover flight (vanilla Mount.Hover).
            _wasAirborne = false;
            _wallSliding = false;
            _canDoubleJump = false;
            _jumpTicksRemaining = 0;
            _fallStartY = GlobalPosition.Y;
            ApplyHoverControlForMount(onFloor, jumpHeld, holdingDown, velocity, out bool hoverUp, out bool hoverDown);
            SpecialEquip!.UpdateMountHover(dt, onFloor, hoverUp, hoverDown, ref velocity);
        }
        else if (flightMount)
        {
            // The Black Spot / Reindeer flight: finite fuel refilled on ground; holding jump
            // thrusts upward while fuel remains, otherwise the mount gently descends/falls.
            _wasAirborne = false;
            _wallSliding = false;
            _canDoubleJump = false;
            _jumpTicksRemaining = 0;
            _fallStartY = GlobalPosition.Y;
            bool thrust = SpecialEquip!.UpdatePirateShipFlight(dt, onFloor, jumpHeld);
            if (thrust)
                velocity.Y = Mathf.MoveToward(velocity.Y, 5.2f, 32f * dt);
            else if (SpecialEquip.PirateShipFlightTicks > 0f)
            {
                if (!onFloor)
                    velocity.Y = Mathf.MoveToward(velocity.Y, -1.4f, 20f * dt);
                else if (velocity.Y > 0f)
                    velocity.Y = 0f;
            }
            else if (!onFloor)
            {
                velocity.Y -= PlayerMovementRules.DefaultGravityWorldPerSec2 * dt;
            }
        }
        else
        {
            // Vanilla RefreshDoubleJumps / wingTime reset while resting on the ground.
            if (onFloor || onLiquidSurface)
                RefreshWingGroundState();

            // ── Vanilla Player.Update normal ground/air/liquid locomotion ──
            // Classic Terraria fall damage (> 25 blocks = 12.5m fall distance; water/liquid
            // surface negates fall damage). Mounts scale damage and add safe fall distance.
            if (_wasAirborne && (onFloor || onLiquidSurface) && !inFluid)
            {
                float fallBlocks = (_fallStartY - GlobalPosition.Y) * gravitySign / Constants.BlockSize;
                if (HasBuff("Stoned"))
                {
                    int dropBlocks = (int)MathF.Floor(MathF.Max(0f, fallBlocks));
                    int stonedFall = StonedFallDamage(dropBlocks);
                    if (stonedFall > 0)
                    {
                        // Vanilla Player fall check: stoned falls use PlayerDeathReason.ByOther(5).
                        TakeDamage(stonedFall, Vector3.Zero, 0f, DamageType.Fall,
                            PlayerDeathSource.ByOther(VanillaDeathOtherPetrified));
                        _invincibilityTimer = 0f; // vanilla immune=false after stoned fall Hurt
                    }
                }
                else if (!NoFallDamageActive)
                {
                    float safeBlocks = 25f + (SpecialEquip?.MountExtraFallBlocks ?? 0) +
                        BootExtraFallBlocks + ClimbingExtraFallBlocks;
                    if (fallBlocks > safeBlocks)
                    {
                        float fallScale = SpecialEquip?.MountFallDamageMultiplier ?? 1f;
                        int fallDmg = Mathf.RoundToInt((fallBlocks - safeBlocks) * 10f * fallScale);
                        if (fallDmg > 0)
                            TakeDamage(fallDmg, Vector3.Zero, 0f, DamageType.Fall);
                    }
                }
            }

            // Handle Jump, Swimming & Cloud in a Bottle Double-Jump (vanilla controlJump).
            // Holding jump keeps resetting upward velocity for jumpHeight ticks; releasing
            // clears the counter so jump height is variable (tap ~1.8 tiles, hold ~6.1).
            bool jumpStarted = false;
            bool holdJumpApplied = false;
            if (jumpHeld && mermanActive && inFluid)
            {
                // Vanilla controlJump merman branch: holding jump continuously sets
                // velocity.Y to jumpSpeed without decrementing the jump counter.
                _jumpTicksRemaining = 0;
                velocity.Y = currentJumpSpeed * gravitySign;
                holdJumpApplied = true;
            }
            else if (jumpHeld)
            {
                if (_jumpTicksRemaining > 0)
                {
                    if (Mathf.Abs(velocity.Y) <= 0.0001f && onFloor)
                    {
                        _jumpTicksRemaining = 0;
                    }
                    else
                    {
                        velocity.Y = currentJumpSpeed * gravitySign;
                        _jumpTicksRemaining--;
                        holdJumpApplied = true;
                    }
                }
                if (_jumpTicksRemaining == 0 && !holdJumpApplied)
                {
                    bool constantMountHeld = onFloor && SpecialEquip?.MountConstantJump == true;
                    bool accFlipper = HasFlipperSwim || mermanActive || (CanFloatInWater && inFluid && !holdingDown);
                    bool flipperKick = inFluid && accFlipper && SpecialEquip?.IsMinecartMount != true;
                    if (inFluid && (jumpPressed || constantMountHeld) && (onFloor || flipperKick))
                    {
                        _jumpTicksRemaining = jumpHeightTicks;
                        velocity.Y = currentJumpSpeed * gravitySign;
                        jumpStarted = true;
                    }
                    else if (!inFluid && !onFloor && WallSlidingActive &&
                        (jumpPressed || autoJumpActive))
                    {
                        // Vanilla JumpMovement sliding wall jump: full jumpHeight, push 3 px/tick away.
                        Vector3 wallDir = _wallSlideDirection;
                        _jumpTicksRemaining = jumpHeightTicks;
                        velocity.Y = currentJumpSpeed * gravitySign;
                        float push = WallJumpPushPxPerTick * PlayerMovementRules.PxPerTickToWorldPerSec;
                        velocity.X = -wallDir.X * push;
                        velocity.Z = -wallDir.Z * push;
                        jumpStarted = true;
                        _fallStartY = GlobalPosition.Y;
                        RefreshDoubleJumpOptions();
                        _wallSliding = false;
                    }
                    else if (!inFluid && onFloor && (jumpPressed || autoJumpActive || constantMountHeld))
                    {
                        // Vanilla autoJump (AmphibianBoots/FrogGear/FrogWebbing): hold jump rebinds.
                        _jumpTicksRemaining = jumpHeightTicks;
                        velocity.Y = currentJumpSpeed * gravitySign;
                        jumpStarted = true;
                    }
                    else if (jumpPressed && TryConsumeDoubleJumpOption(out float doubleJumpFactor))
                    {
                        _jumpTicksRemaining = Mathf.Max(1, (int)(jumpHeightTicks * doubleJumpFactor));
                        velocity.Y = currentJumpSpeed * gravitySign;
                        jumpStarted = true;
                        _fallStartY = GlobalPosition.Y;
                        SoundManager.PlayDoubleJump();
                    }
                }
            }
            else
            {
                _jumpTicksRemaining = 0;
            }

            // Vanilla Player.Update order: JumpMovement -> WallslideMovement -> rocketBoots -> DashMovement -> gravity.
            UpdateWallSlide(ref velocity, direction, holdingUp, holdingDown, gravityWorld, dt);
            UpdateRocketBoots(ref velocity, jumpHeld, jumpStarted, currentJumpSpeed);
            StepNinjaDashFromInput(ref velocity, movementBlocked);

            // Vanilla gravity + maxFallSpeed (Featherfall slowFall divides gravity by 3, or
            // by 10 while holding Up, capping fall speed at maxFall/3 or maxFall/10).
            // Wings replace gravity with WingMovement while flag19 (jump held, wingTime > 0).
            bool slowFallActive = Buffs.HasBuff("Featherfall") && !inFluid && !specialFlight && !trackRiding;
            float activeGravity = gravityWorld;
            bool wingFlightActive = TryApplyWingFlight(ref velocity, jumpHeld, holdingUp,
                holdingDown, direction, currentJumpSpeed, gravitySign, maxFallWorld);
            if (wingFlightActive)
            {
                // Vanilla hasWings negates fall damage; keep the fall origin fresh while flying.
                _fallStartY = GlobalPosition.Y;
            }
            else
            {
                if (slowFallActive && !holdingDown)
                    activeGravity *= holdingUp ? 0.1f : 1f / 3f;
                velocity.Y -= activeGravity * gravitySign * dt;
                if (velocity.Y * gravitySign < -maxFallWorld)
                    velocity.Y = -maxFallWorld * gravitySign;
                if (slowFallActive)
                {
                    if (!holdingDown)
                    {
                        float cap = maxFallWorld * (holdingUp ? 0.1f : 1f / 3f);
                        if (velocity.Y * gravitySign < -cap)
                            velocity.Y = -cap * gravitySign;
                    }
                    // slowFall resets fallStart every tick (vanilla no fall damage).
                    _fallStartY = GlobalPosition.Y;
                }
            }

            // Vanilla collision zeroes downward velocity when resting on the ground; skips
            // gravity accumulation while standing still so floor contact stays stable.
            if (onFloor && !jumpStarted && !holdJumpApplied && !wingFlightActive &&
                velocity.Y * gravitySign < 0f)
                velocity.Y = 0f;

            if (jumpStarted)
            {
                _wasAirborne = true;
                _fallStartY = GlobalPosition.Y;
            }
            else if (onFloor || onLiquidSurface || inFluid)
            {
                _wasAirborne = false;
                _fallStartY = GlobalPosition.Y;
                // Vanilla RefreshDoubleJumps only fires when resting/grounded (velocity.Y == 0).
                if (onFloor)
                    RefreshDoubleJumpOptions();
            }
            else
            {
                if (!_wasAirborne)
                {
                    _wasAirborne = true;
                    _fallStartY = GlobalPosition.Y;
                }
                else if ((GlobalPosition.Y - _fallStartY) * gravitySign > 0f)
                {
                    _fallStartY = GlobalPosition.Y;
                }
            }

        }

        if (!trackHandled && _dashDelay >= 0)
            ApplyHorizontalMovement(ref velocity, direction, dt, onFloor, onLiquidSurface,
                fluidMoveScale, null, holdingDown && jumpHeld && _wingTime > 0f);

        Velocity = velocity;
        MoveAndSlide();
        ClampToWorldBounds();
    }

    /// <summary>Vanilla Player.HorizontalMovement() mapped to 3D horizontal X/Z velocity.</summary>
    private void ApplyHorizontalMovement(ref Vector3 velocity, Vector3 direction, float dt,
        bool onFloor, bool onLiquidSurface, float fluidMoveScale, string? floorBlockOverride,
        bool wingDownHoverRequested = false)
    {
        if (SpecialEquip?.IsMounted == true)
        {
            // Vanilla mount movement: RunSpeed caps normal acceleration, DashSpeed is
            // reached via the slow secondary acceleration branch (Unicorn, Goat, Horses).
            float trueScale = PlayerMovementRules.PxPerTickToWorldPerSec;
            float mountAccel = SpecialEquip.MountAccelerationMetersPerSecond2 * trueScale *
                Mathf.Max(0.5f, fluidMoveScale);
            bool airborne = !onFloor;
            float runSpeed = SpecialEquip.MountRunSpeedMeters(airborne) * trueScale * fluidMoveScale;
            float dashSpeed = Mathf.Max(runSpeed,
                SpecialEquip.MountDashSpeedMeters(airborne) * trueScale * fluidMoveScale);
            if (direction != Vector3.Zero)
            {
                Vector3 d = new Vector3(direction.X, 0f, direction.Z);
                if (d.LengthSquared() > 0.0001f) d = d.Normalized();
                Vector3 horiz = new Vector3(velocity.X, 0f, velocity.Z);
                float parallel = horiz.Dot(d);
                bool aboveRun = parallel >= runSpeed - 0.12f;
                float targetSpeed = aboveRun ? dashSpeed : runSpeed;
                float rate = aboveRun ? mountAccel * 0.2f : mountAccel;
                if (parallel < 0f && targetSpeed > 0f) rate = Mathf.Max(rate, mountAccel);
                float newParallel = Mathf.MoveToward(parallel, targetSpeed, rate * dt);
                Vector3 perp = horiz - d * parallel;
                perp = perp.MoveToward(Vector3.Zero, mountAccel * dt);
                velocity.X = d.X * newParallel + perp.X;
                velocity.Z = d.Z * newParallel + perp.Z;
            }
            else
            {
                float decel = onFloor
                    ? Mathf.Max(mountAccel * 2f, 8f * trueScale)
                    : Mathf.Max(mountAccel, 2.4f * trueScale);
                velocity.X = Mathf.MoveToward(velocity.X, 0f, decel * dt);
                velocity.Z = Mathf.MoveToward(velocity.Z, 0f, decel * dt);
            }
            return;
        }

        float scale = PlayerMovementRules.PxPerTickToWorldPerSec;
        float shadowSpeed = Equipment.HasShadowScaleSet ? 1.15f : 1f;
        float shadowAccel = Equipment.HasShadowScaleSet ? 1.75f : 1f;
        float maxSpeed = EffectiveSpeed * scale * fluidMoveScale;
        float accelMultiplier = (1f + PositiveMoveSpeedBonus) * StrongestMoveSpeedDebuff;
        float accel = PlayerMovementRules.DefaultRunAccelerationWorld * accelMultiplier * shadowAccel * fluidMoveScale;
        float slowdown = PlayerMovementRules.DefaultRunSlowdownWorld * shadowAccel * fluidMoveScale;
        bool grounded = onFloor || onLiquidSurface || Mathf.Abs(velocity.Y) <= 0.0001f;
        float accRunSpeedPx = AccRunSpeedPixelsPerTick;
        ApplyWingAirLogicTweaks(ref accRunSpeedPx, ref accel, ref slowdown,
            wingDownHoverRequested, velocity.Y);
        float accRunSpeed = accRunSpeedPx * shadowSpeed * scale * fluidMoveScale;
        // Vanilla Player.cs 21612-21616: while Psycho Knife is selected and stealth < 1,
        // maxRunSpeed is halved progressively and accRunSpeed is clamped to maxRunSpeed.
        if (SelectedItemIsPsychoKnife && PsychoStealth < 1f)
            accRunSpeed = maxSpeed;

        // Vanilla Player.Update floor/projectile-on-ground modifiers (Player.cs 21541-21562).
        string floorBlock = floorBlockOverride ?? (grounded ? GetStandingFloorBlockForBoots() : string.Empty);
        int floorTile = FloorTileIdForBoots(floorBlock);
        var boot = ResolveBootLoadout();
        if (boot.DesertBoots && IsSandTileForBoots(floorTile))
        {
            maxSpeed *= SandBootsSpeedFactor;
            accRunSpeed *= SandBootsSpeedFactor;
            accel *= SandBootsSpeedFactor;
            slowdown *= SandBootsSpeedFactor;
        }
        else if (floorTile == 197) // FrozenSlimeBlock slippy2
        {
            accel *= 0.6f;
            slowdown = 0f;
            if (boot.IceSkate)
            {
                accel *= 3.5f;
                maxSpeed *= IceSkateMaxSpeedFactor;
            }
        }
        else if (IsIceSkateSlipperyTile(floorTile))
        {
            accel *= 0.7f;
            if (boot.IceSkate)
            {
                accel *= 3.5f;
                maxSpeed *= IceSkateMaxSpeedFactor;
            }
            else
            {
                slowdown *= 0.1f;
            }
        }

        velocity = PlayerMovementRules.StepHorizontal(
            velocity, direction, maxSpeed, accel, slowdown, grounded, dt, accRunSpeed);
        // Vanilla Player.UpdateBuffs buff 194 (WindPushed) in SceneMetrics.ZoneSandstorm:
        // Player.HorizontalMovement wind push (0.06 * sign(wind), >0.5 *1.37, airborne *1.5,
        // steering *0.8 clamped ±0.072 px/tick).
        var events = _main?.WorldEvents;
        if (events != null && events.SandstormZoneVisible && !events.PlayerBehindBackwall)
        {
            float windPx = Math.Sign(events.WindSpeedCurrent) * 0.06f;
            if (Math.Abs(events.WindSpeedCurrent) > 0.5f) windPx *= 1.37f;
            if (Math.Abs(velocity.Y) > 0.0001f) windPx *= 1.5f;
            bool steering = Math.Abs(direction.X) > 0.0001f || Math.Abs(direction.Z) > 0.0001f;
            if (steering) windPx = Mathf.Clamp(windPx * 0.8f, -0.072f, 0.072f);
            velocity.X += windPx * PlayerMovementRules.PxPerTick2ToWorldPerSec2 * dt;
            SandstormWindPushed = true;
        }
        else
        {
            SandstormWindPushed = false;
        }
    }

    public bool SandstormWindPushed { get; private set; }

    public Vector3 ApplyHorizontalMovementForTest(Vector3 velocity, Vector3 direction, float dt)
    {
        var result = velocity;
        ApplyHorizontalMovement(ref result, direction, dt, true, false, 1f, null);
        return result;
    }

    /// <summary>Deterministic horizontal movement step on an explicit floor block ID.</summary>
    public Vector3 ApplyHorizontalMovementOnBlockForTest(Vector3 velocity, Vector3 direction,
        float dt, string floorBlockId)
    {
        var result = velocity;
        ApplyHorizontalMovement(ref result, direction, dt, true, false, 1f, floorBlockId);
        return result;
    }
}
