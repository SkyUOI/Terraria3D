using System;
using Godot;
using Terraria3D.entities.components;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_075 (NPC.cs 29962-30170) for Martian Scutlix Gunner 390.
/// The combined actor carries the Scutlix mount 391 AI_003 movement profile
/// (5/.25/.7, flag8=false) and the rider 390 AI_075 attack timer:
/// rider center = mount center + 14 px up; ai[1] runs 0..60 (-60 after fire,
/// -30 justHit); with line of sight and target within 700 px, ai[1] == 60 and
/// target in facing direction fires Projectile 438 (speed 7 per update with
/// extraUpdates=3) from rider +4 px up using +-50 jitter and independent
/// 80..120% X/Y scaling; otherwise ai[2] tracks a 1..5 aim direction code.
/// </summary>
public partial class MartianEnemy
{
    public const float Ai075Pixel = Enemy.Ai003FighterPixel;
    public const float Ai075RiderOffsetUpPx = 14f;
    public const float Ai075MuzzleOffsetUpPx = 4f;
    public const float Ai075AttackCycleTicks = 60f;
    public const float Ai075FireCooldownTicks = -60f;
    public const float Ai075JustHitTicks = -30f;
    public const float Ai075MaxRangePx = 700f;
    public const int Ai075JitterPx = 50;
    public const int Ai075ScaleMinPercent = 80;
    public const int Ai075ScaleMaxPercent = 120;
    public const float Ai075ScaleFactor = 0.01f;
    public const float Ai075ProjectileSpeedPx = 7f;
    public const int Ai075ProjectileDamage = 30;
    public const int Ai075ProjectileFrames = 1;
    public const float Ai075ProjectilePixelSize = 0.06f;
    public const float Ai075ProjectileExtraUpdatesMultiplier = 4f;
    public const float Ai075ProjectileLifeSeconds = 60f;

    public struct Ai075State
    {
        public float Ai1;
        public int Ai2;
        public bool FireThisTick;
        public Vector3 ShotVelocityPx;
    }

    public struct Ai075Context
    {
        public bool TargetValid;
        public bool CanHit;
        public bool FacingMatches;
        public Vector3 FacingAxis;
        public Vector3 ToTargetCenterPx;
        public bool JustHit;
        public int ShotJitterXPx;
        public int ShotJitterYPx;
        public int ShotScaleXPercent;
        public int ShotScaleYPercent;
    }

    private static Vector3 Ai075Horizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static int Ai075DirectionCode(float horizontal, float screenDown)
    {
        float absX = Mathf.Abs(horizontal);
        float absY = Mathf.Abs(screenDown);
        if (absY > absX * 2f)
            return screenDown > 0f ? 1 : 5;
        if (absX > absY * 2f)
            return 3;
        return screenDown > 0f ? 2 : 4;
    }

    public static Ai075State StepAi075State(Ai075State state,
        in Ai075Context ctx)
    {
        state.FireThisTick = false;
        state.ShotVelocityPx = Vector3.Zero;
        if (state.Ai1 < Ai075AttackCycleTicks)
            state.Ai1 += 1f;
        if (ctx.JustHit)
            state.Ai1 = Ai075JustHitTicks;

        Vector3 toTarget = ctx.ToTargetCenterPx;
        float distance = toTarget.Length();
        if (!ctx.TargetValid || !ctx.CanHit || distance >= Ai075MaxRangePx)
            return state;

        Vector3 axis = Ai075Horizontal(ctx.FacingAxis);
        axis = axis.LengthSquared() > 0.000001f
            ? axis.Normalized()
            : Vector3.Right;
        float dx = toTarget.Dot(axis);
        float dyScreen = -toTarget.Y;
        if (state.Ai1 == Ai075AttackCycleTicks && ctx.FacingMatches)
        {
            state.Ai1 = Ai075FireCooldownTicks;
            // NPC.cs 30131-30141: aim from base.Center - UnitY*4 (4 px
            // screen-up / Godot +4 Y muzzle), not from the rider center.
            Vector3 muzzleTarget = toTarget -
                Vector3.Up * Ai075MuzzleOffsetUpPx;
            float aimDx = muzzleTarget.Dot(axis);
            float aimDyScreen = -muzzleTarget.Y;
            float fx = (aimDx + ctx.ShotJitterXPx) *
                (ctx.ShotScaleXPercent * Ai075ScaleFactor);
            float fy = (aimDyScreen + ctx.ShotJitterYPx) *
                (ctx.ShotScaleYPercent * Ai075ScaleFactor);
            float length = Mathf.Sqrt(fx * fx + fy * fy);
            if (length <= 0.0001f || !float.IsFinite(length))
            {
                // Vanilla fallback -Vector2.UnitY (screen up) -> Godot +Y.
                state.ShotVelocityPx = Vector3.Up * Ai075ProjectileSpeedPx;
            }
            else
            {
                float vx = fx / length * Ai075ProjectileSpeedPx;
                float vyScreen = fy / length * Ai075ProjectileSpeedPx;
                state.ShotVelocityPx = axis * vx +
                    Vector3.Up * -vyScreen;
            }
            state.FireThisTick = true;
        }
        else
        {
            state.Ai2 = Ai075DirectionCode(dx, dyScreen);
        }
        return state;
    }

    // ===== Runtime =====

    private bool _ai075Initialized;
    private Enemy.Ai003FighterProfile _ai075MountProfile;
    private Enemy.Ai003FighterState _ai075MountState;
    private Ai075State _ai075State;
    private float _ai075Accumulator;
    private bool _ai075HasLastPos;
    private Vector3 _ai075LastPos;
    private bool _ai075JustHit;
    private int _ai075MountJumps;
    private int _ai075MountStepUps;
    private int _ai075ShotsFired;
    private int _ai075LastShotDamage;
    private Vector3 _ai075LastShotVelocityPx;
    private Vector3 _ai075DisplayVelocity;

    public bool IsAi075ScutlixGunner => NpcId == 390;
    public float Ai075Ai1 => _ai075State.Ai1;
    public int Ai075Ai2 => _ai075State.Ai2;
    public int Ai075ShotsFired => _ai075ShotsFired;
    public int Ai075LastShotDamage => _ai075LastShotDamage;
    public Vector3 Ai075LastShotVelocityPx => _ai075LastShotVelocityPx;
    public float Ai075MountAi0 => _ai075MountState.Ai0;
    public float Ai075MountAi1 => _ai075MountState.Ai1;
    public float Ai075MountAi2 => _ai075MountState.Ai2;
    public float Ai075MountAi3 => _ai075MountState.Ai3;
    public Vector3 Ai075MountVelocityPx => _ai075MountState.VelocityPx;
    public Vector3 Ai075MountHeading => _ai075MountState.Heading;
    public float Ai075MountBaseMaxSpeedPx => _ai075MountProfile.BaseMaxSpeedPx;
    public int Ai075MountJumps => _ai075MountJumps;
    public int Ai075MountStepUps => _ai075MountStepUps;

    private void EnsureAi075Initialized()
    {
        if (_ai075Initialized) return;
        _ai075Initialized = true;
        _ai075MountProfile = Enemy.ResolveAi003FighterProfile("MartianEnemy_391");
        _ai075MountState = new Enemy.Ai003FighterState
        {
            Heading = Vector3.Right,
            FacingSign = 1,
        };
        _ai075State = default;
        _ai075Accumulator = 0f;
        _ai075HasLastPos = false;
        _ai075LastPos = GlobalPosition;
        _ai075JustHit = false;
        _ai075MountJumps = 0;
        _ai075MountStepUps = 0;
        _ai075ShotsFired = 0;
        _ai075LastShotDamage = 0;
        _ai075LastShotVelocityPx = Vector3.Zero;
        _ai075DisplayVelocity = Vector3.Zero;
    }

    private bool Ai075CanHitFrom(Vector3 from, Vector3 to)
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private void TickAi075ScutlixGunner(float dt)
    {
        if (NpcId != 390 || IsDead || dt <= 0f) return;
        EnsureAi075Initialized();
        if (!_ai075MountProfile.Valid) return;
        _ai075Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_ai075Accumulator);
        if (steps <= 0) return;
        _ai075Accumulator -= steps;
        bool justHit = _ai075JustHit;
        _ai075JustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi075RuntimeTick(justHit && i == 0);
        }
        _ai075DisplayVelocity = MartianAi003Horizontal(
            _ai075MountState.VelocityPx) *
            (Enemy.Ai003FighterPixel * 60f);
        Velocity = _ai075DisplayVelocity;
    }

    private void StepAi075RuntimeTick(bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
        {
            var players = GetTree()?.GetNodesInGroup("player");
            target = players != null && players.Count > 0
                ? players[0] as Player
                : null;
        }
        bool targetValid = target != null &&
            GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 targetHeading = Vector3.Zero;
        bool targetAtOrAboveBottom = false;
        bool playerOverlap = false;
        float horizontalDistancePx = 900f;
        float verticalDeltaPx = 0f;
        float targetCenterDistancePx = 900f;
        float playerBottom = GlobalPosition.Y;
        if (targetValid && target != null)
        {
            targetHeading = MartianAi003Normalize(
                target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Enemy.Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Enemy.Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Enemy.Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
        }

        bool onFloor = ProbeMartianAi003Grounded();
        float halfHeight = MartianAi003ColliderHalfHeight();
        float radius = MartianAi003ColliderRadius();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;
        if (targetValid)
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;

        bool night = main?.IsNight == true;
        bool topAboveSurface = MartianAi003TopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool martianInvasion = main?.WorldEvents?.MartianMadnessActive == true;
        bool discouraged = dayAboveSurface && !SpawnedFromStatue && !graveyard &&
            !eclipse && !martianInvasion;

        bool moved = _ai075HasLastPos &&
            MartianAi003Horizontal(GlobalPosition - _ai075LastPos)
                .LengthSquared() > 0.00000001f;
        _ai075LastPos = GlobalPosition;
        _ai075HasLastPos = true;

        Vector3 heading = MartianAi003Normalize(_ai075MountState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_ai075MountState.Ai3 < 60f && !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeMartianAi003Ahead(probeHeading, radius,
            out bool footSolid, out bool torsoBlocked, out bool headBlocked,
            out bool aboveHeadBlocked, out bool stepPossible,
            out bool ledgeNoFloor);
        bool expert = LootComponent.IsExpertDifficulty(main?.WorldDifficulty);
        bool expertJump = false;
        if (targetValid && target != null && expert && onFloor &&
            horizontalDistancePx < Enemy.Ai003FighterExpertHorizontalLimitPx &&
            playerBottom > selfTop)
        {
            float verticalGapPx = (playerBottom - selfTop) /
                Enemy.Ai003FighterPixel;
            if (verticalGapPx > 0f &&
                verticalGapPx < Enemy.Ai003FighterExpertVerticalLimitPx &&
                MartianAi003WorldCanHit(target))
                expertJump = true;
        }

        var mountCtx = new Enemy.Ai003FighterContext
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
            StepUpPossible = stepPossible,
            LedgeAheadNoFloor = ledgeNoFloor,
            TargetAtOrAboveBottom = targetAtOrAboveBottom,
            ExpertJumpAvailable = expertJump,
            HorizontalDistanceToTargetPx = horizontalDistancePx,
            VerticalCenterDeltaPx = verticalDeltaPx,
            TargetCenterDistancePx = targetCenterDistancePx,
            DoorAhead = false,
            BloodMoon = bloodMoon,
            GoodWorld = WorldPlan.GetGoodWorld,
            ExpertMode = expert,
        };
        var mountState = Enemy.StepAi003FighterState(
            _ai075MountState, _ai075MountProfile, mountCtx);
        mountState = MoveAi075Mount(mountState, onFloor, stepPossible, radius);
        if (mountState.JumpedThisTick)
            _ai075MountJumps++;
        _ai075MountState = mountState;

        if (!targetValid || target == null) return;
        float px = Ai075Pixel;
        Vector3 riderCenter = GlobalPosition +
            Vector3.Up * (Ai075RiderOffsetUpPx * px);
        Vector3 targetDelta = target.GlobalPosition - riderCenter;
        Vector3 mountHeading = MartianAi003Normalize(_ai075MountState.Heading);
        if (mountHeading.LengthSquared() < 0.000001f)
            mountHeading = targetHeading;
        bool facingMatches =
            MartianAi003Horizontal(targetDelta).Dot(mountHeading) > 0f;
        bool canHit = Ai075CanHitFrom(riderCenter, target.GlobalPosition);
        var riderCtx = new Ai075Context
        {
            TargetValid = true,
            CanHit = canHit,
            FacingMatches = facingMatches,
            FacingAxis = mountHeading,
            ToTargetCenterPx = targetDelta / px,
            JustHit = justHit,
            ShotJitterXPx = GD.RandRange(-Ai075JitterPx, Ai075JitterPx),
            ShotJitterYPx = GD.RandRange(-Ai075JitterPx, Ai075JitterPx),
            ShotScaleXPercent = GD.RandRange(
                Ai075ScaleMinPercent, Ai075ScaleMaxPercent),
            ShotScaleYPercent = GD.RandRange(
                Ai075ScaleMinPercent, Ai075ScaleMaxPercent),
        };
        _ai075State = StepAi075State(_ai075State, in riderCtx);
        // Vanilla AI_075 type 390: while mount 391 is active, DiscourageDespawn(60).
        RequestMartianDespawnDiscourage(60);
        if (_ai075State.FireThisTick)
        {
            Vector3 origin = riderCenter +
                Vector3.Up * (Ai075MuzzleOffsetUpPx * px);
            SpawnAi075Bolt(main, origin, _ai075State.ShotVelocityPx);
        }
    }

    private Enemy.Ai003FighterState MoveAi075Mount(
        Enemy.Ai003FighterState state, bool onFloor, bool stepPossible,
        float radius)
    {
        Vector3 stateHeading = MartianAi003Normalize(state.Heading);
        float stateAlong = MartianAi003Horizontal(state.VelocityPx)
            .Dot(stateHeading);
        if (onFloor && stepPossible && state.VelocityPx.Y <= 0.001f &&
            stateAlong > 0.05f)
        {
            GlobalPosition += Vector3.Up * (Constants.BlockSize + 0.02f) +
                stateHeading * (radius + 0.08f);
            _ai075MountStepUps++;
        }
        Vector3 motion = state.VelocityPx * Enemy.Ai003FighterPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return state;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f && state.VelocityPx.Y <= 0f)
            state.VelocityPx.Y = 0f;
        else if (normal.Y < -0.5f && state.VelocityPx.Y > 0f)
            state.VelocityPx.Y = 0f;
        Vector3 normalHorizontal = MartianAi003Horizontal(normal);
        if (normalHorizontal.LengthSquared() > 0.01f)
        {
            normalHorizontal = normalHorizontal.Normalized();
            Vector3 horizontal = MartianAi003Horizontal(state.VelocityPx);
            float into = horizontal.Dot(normalHorizontal);
            if (into < 0f)
            {
                horizontal -= normalHorizontal * into;
                state.VelocityPx.X = horizontal.X;
                state.VelocityPx.Z = horizontal.Z;
            }
        }
        return state;
    }

    private void SpawnAi075Bolt(Main? main, Vector3 origin,
        Vector3 velocityPxPerUpdate)
    {
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return;
        float px = Ai075Pixel;
        Vector3 velocity = velocityPxPerUpdate *
            (px * 60f * Ai075ProjectileExtraUpdatesMultiplier);
        var projectile = main.SpawnManager.SpawnHostileProjectile(
            origin, velocity, new Color(0.45f, 0.88f, 1f),
            ShotDamage, 0.32f, Ai075ProjectileLifeSeconds, Player,
            "Projectile_438", Ai075ProjectileFrames,
            Ai075ProjectilePixelSize, 12f, false, TypeId, this);
        if (projectile == null) return;
        projectile.AddToGroup("martian_projectile");
        main.Network?.TrackHostBossProjectile(projectile);
        PlayEnemySound("Item_12");
        AttackCount++;
        _ai075ShotsFired++;
        _ai075LastShotDamage = ShotDamage;
        _ai075LastShotVelocityPx = velocityPxPerUpdate;
    }

    /// <summary>Deterministic test helper for AI_075 rider timer/aim state.</summary>
    public void SetAi075StateForTest(float ai1, int ai2)
    {
        EnsureAi075Initialized();
        _ai075State.Ai1 = ai1;
        _ai075State.Ai2 = ai2;
        _ai075State.FireThisTick = false;
        _ai075State.ShotVelocityPx = Vector3.Zero;
        _ai075Accumulator = 0f;
    }

    /// <summary>Deterministic test helper: advance runtime ticks without frame waits.</summary>
    public void AdvanceAi075ForTest(int ticks)
    {
        if (NpcId != 390 || IsDead) return;
        EnsureAi075Initialized();
        for (int i = 0; i < Math.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepAi075RuntimeTick(false);
        }
        _ai075DisplayVelocity = MartianAi003Horizontal(
            _ai075MountState.VelocityPx) *
            (Enemy.Ai003FighterPixel * 60f);
        Velocity = _ai075DisplayVelocity;
    }
}
