using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla NPC 619 Blood Squid AI_005_EaterOfSouls special branch
/// (NPC.cs SetDefaults 14419-14433, AI_005 42553-43107; type 619 branches
/// 42560, 42622, 42724, 42743, 42753, 42883, 42894, 42920, 42942, 43074).
/// Uses fixed-Z side-view pixel mapping like Dreadnautilus AI_117:
/// screen X -> world X, screen Y down -> -Godot Y.
/// </summary>
public partial class BloodMoonFishingEnemy
{
    public const float Ai005SquidPixel = 0.03125f;
    public const float Ai005SquidMaxSpeedPx = 6f;
    public const float Ai005SquidAccelPx = 0.1f;
    public const float Ai005SquidWobblePx = 0.023f;
    public const float Ai005SquidCloseBoostPx = 0.007f;
    public const float Ai005SquidCollisionDamp = 0.7f;
    public const float Ai005SquidWetLiftPx = 0.3f;
    public const float Ai005SquidDayLiftPx = 0.3f;
    public const float Ai005SquidSpawnUpPx = 6f;
    public const int Ai005SquidAlphaStart = 255;
    public const int Ai005SquidAlphaFadePerTick = 15;
    public const float Ai005SquidShootIntervalTicks = 120f;
    public const float Ai005SquidJustHitTimerBonus = 10f;
    public const float Ai005SquidRecoilPx = 5f;
    public const float Ai005SquidShotSpeedPx = 15f;
    public const float Ai005SquidShotRangePx = 400f;
    public const float Ai005SquidOutOfRangeTimer = 50f;
    public const int Ai005SquidBaseShotDamage = 35;
    public const float Ai005SquidWidthPx = 44f;
    public const float Ai005SquidHeightPx = 44f;
    public const float Ai005SquidPlayerHalfHeightPx = 21f;

    public struct Ai005SquidState
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public float Ai0;
        public float LocalAi0;
        public float Alpha;
        public float Rotation;
        public int Direction;
        public int SpriteDirection;
    }

    public struct Ai005SquidContext
    {
        public bool TargetAlive;
        public bool PlayerDead;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public float TargetTopLeftYPx;
        public float CenterDistancePx;
        public bool FiringDistanceCheck;
        public bool CanHit;
        public bool JustHit;
        public bool CollideX;
        public bool CollideY;
        public float OldVelocityXPx;
        public float OldVelocityYScreenPx;
        public bool Wet;
        public bool DayTime;
        public int ShotJitterX;
        public int ShotJitterY;
    }

    public struct Ai005SquidEvents
    {
        public bool SpawnDustBurst;
        public bool TrailDust;
        public bool DayEncourageDespawn;
        public bool ShotFired;
        public float ShotOriginXPx;
        public float ShotOriginYPx;
        public float ShotVelocityXPx;
        public float ShotVelocityYScreenPx;

        public void Reset()
        {
            SpawnDustBurst = false;
            TrailDust = false;
            DayEncourageDespawn = false;
            ShotFired = false;
            ShotOriginXPx = 0f;
            ShotOriginYPx = 0f;
            ShotVelocityXPx = 0f;
            ShotVelocityYScreenPx = 0f;
        }
    }

    public static float Ai005SquidSnap8(float value) => (int)(value / 8f) * 8f;

    /// <summary>One fixed 60 Hz tick of vanilla AI_005 type 619 Blood Squid.</summary>
    public static Ai005SquidState StepAi005SquidState(Ai005SquidState state,
        in Ai005SquidContext ctx, ref Ai005SquidEvents events)
    {
        events.Reset();

        if (ctx.DayTime)
        {
            state.VelocityYScreenPx -= Ai005SquidDayLiftPx;
            events.DayEncourageDespawn = true;
        }

        if (state.Alpha == Ai005SquidAlphaStart)
        {
            state.SpriteDirection = state.Direction;
            state.VelocityYScreenPx = -Ai005SquidSpawnUpPx;
            events.SpawnDustBurst = true;
        }
        state.Alpha -= Ai005SquidAlphaFadePerTick;
        if (state.Alpha < 0f) state.Alpha = 0f;
        if (state.Alpha != 0f)
            events.TrailDust = true;

        // 8 px grid snapping uses C# int truncation toward zero like vanilla.
        float targetX = Ai005SquidSnap8(ctx.TargetCenterXPx);
        float targetY = Ai005SquidSnap8(ctx.TargetCenterYPx);
        float centerX = Ai005SquidSnap8(state.CenterXPx);
        float centerY = Ai005SquidSnap8(state.CenterYPx);
        float num4 = targetX - centerX;
        float num5 = targetY - centerY;
        float num6 = MathF.Sqrt(num4 * num4 + num5 * num5);
        float num7 = num6;
        if (num6 == 0f)
        {
            num4 = state.VelocityXPx;
            num5 = state.VelocityYScreenPx;
        }
        else
        {
            float scale = Ai005SquidMaxSpeedPx / num6;
            num4 *= scale;
            num5 *= scale;
        }

        // type 619 is in flag4 (always wobble) and has raw distance close boost.
        state.Ai0 += 1f;
        if (state.Ai0 > 0f)
            state.VelocityYScreenPx += Ai005SquidWobblePx;
        else
            state.VelocityYScreenPx -= Ai005SquidWobblePx;
        if (state.Ai0 < -100f || state.Ai0 > 100f)
            state.VelocityXPx += Ai005SquidWobblePx;
        else
            state.VelocityXPx -= Ai005SquidWobblePx;
        if (state.Ai0 > 200f)
            state.Ai0 = -200f;

        if (num7 < 150f)
        {
            state.VelocityXPx += num4 * Ai005SquidCloseBoostPx;
            state.VelocityYScreenPx += num5 * Ai005SquidCloseBoostPx;
        }

        if (ctx.PlayerDead)
        {
            num4 = state.Direction * (Ai005SquidMaxSpeedPx * 0.5f);
            num5 = -Ai005SquidMaxSpeedPx * 0.5f;
        }
        else if (ctx.TargetAlive &&
            state.CenterYPx > ctx.TargetCenterYPx - 200f)
        {
            state.VelocityYScreenPx -= 0.3f;
        }

        state.Rotation = MathF.Atan2(num5, num4) - 1.57f;

        // type 619 flag5=false: single accel step per axis, no double accel.
        if (state.VelocityXPx < num4)
            state.VelocityXPx += Ai005SquidAccelPx;
        else if (state.VelocityXPx > num4)
            state.VelocityXPx -= Ai005SquidAccelPx;
        if (state.VelocityYScreenPx < num5)
            state.VelocityYScreenPx += Ai005SquidAccelPx;
        else if (state.VelocityYScreenPx > num5)
            state.VelocityYScreenPx -= Ai005SquidAccelPx;

        if (ctx.CollideX)
        {
            state.VelocityXPx = ctx.OldVelocityXPx * -Ai005SquidCollisionDamp;
            if (state.Direction == -1 && state.VelocityXPx > 0f &&
                state.VelocityXPx < 2f)
                state.VelocityXPx = 2f;
            if (state.Direction == 1 && state.VelocityXPx < 0f &&
                state.VelocityXPx > -2f)
                state.VelocityXPx = -2f;
        }
        if (ctx.CollideY)
        {
            state.VelocityYScreenPx = ctx.OldVelocityYScreenPx * -Ai005SquidCollisionDamp;
            if (state.VelocityYScreenPx > 0f && state.VelocityYScreenPx < 1.5f)
                state.VelocityYScreenPx = 2f;
            if (state.VelocityYScreenPx < 0f && state.VelocityYScreenPx > -1.5f)
                state.VelocityYScreenPx = -2f;
        }

        if (ctx.Wet)
        {
            if (state.VelocityYScreenPx > 0f)
                state.VelocityYScreenPx *= 0.95f;
            state.VelocityYScreenPx -= Ai005SquidWetLiftPx;
            if (state.VelocityYScreenPx < -2f)
                state.VelocityYScreenPx = -2f;
        }

        if (!ctx.PlayerDead && ctx.TargetAlive)
        {
            if (ctx.JustHit)
                state.LocalAi0 += Ai005SquidJustHitTimerBonus;
            state.LocalAi0 += 1f;
            if (state.LocalAi0 >= Ai005SquidShootIntervalTicks)
            {
                if (ctx.TargetAlive && ctx.FiringDistanceCheck && ctx.CanHit)
                {
                    if (ctx.CenterDistancePx < Ai005SquidShotRangePx)
                    {
                        float dx = ctx.TargetCenterXPx - state.CenterXPx;
                        float dy = ctx.TargetTopLeftYPx - state.CenterYPx;
                        float length = MathF.Sqrt(dx * dx + dy * dy);
                        float dirX = 0f, dirY = 0f;
                        if (length > 0.0001f)
                        {
                            dirX = dx / length;
                            dirY = dy / length;
                        }
                        state.VelocityXPx = -dirX * Ai005SquidRecoilPx;
                        state.VelocityYScreenPx = -dirY * Ai005SquidRecoilPx;
                        state.LocalAi0 = 0f;

                        events.ShotOriginXPx = state.CenterXPx;
                        events.ShotOriginYPx = state.CenterYPx;
                        float shotDx = ctx.TargetCenterXPx + ctx.ShotJitterX -
                            state.CenterXPx;
                        float shotDy = ctx.TargetTopLeftYPx + ctx.ShotJitterY -
                            state.CenterYPx;
                        float shotLen = MathF.Sqrt(shotDx * shotDx + shotDy * shotDy);
                        if (shotLen > 0.0001f)
                        {
                            shotDx /= shotLen;
                            shotDy /= shotLen;
                        }
                        events.ShotVelocityXPx = shotDx * Ai005SquidShotSpeedPx;
                        events.ShotVelocityYScreenPx = shotDy * Ai005SquidShotSpeedPx;
                        events.ShotFired = true;
                    }
                    else
                    {
                        state.LocalAi0 = Ai005SquidOutOfRangeTimer;
                    }
                }
                else
                {
                    state.LocalAi0 = Ai005SquidOutOfRangeTimer;
                }
            }
        }

        state.CenterXPx += state.VelocityXPx;
        state.CenterYPx += state.VelocityYScreenPx;
        return state;
    }

    private bool _ai005SquidActive;
    private Ai005SquidState _ai005SquidState;
    private Ai005SquidEvents _ai005SquidEvents;
    private float _ai005SquidAccumulator;
    private float _ai005SquidAnchorZ;
    private bool _ai005SquidJustHit;
    private bool _ai005SquidCollideXPending;
    private bool _ai005SquidCollideYPending;
    private float _ai005SquidOldVxPending;
    private float _ai005SquidOldVyPending;
    private bool _ai005SquidDayDespawnRequested;

    public bool IsAi005Squid => _ai005SquidActive;
    public Ai005SquidState Ai005SquidSnapshot => _ai005SquidState;
    public float Ai005SquidAi0 => _ai005SquidState.Ai0;
    public float Ai005SquidLocalAi0 => _ai005SquidState.LocalAi0;
    public float Ai005SquidAlpha => _ai005SquidState.Alpha;
    public float Ai005SquidCenterXPx => _ai005SquidState.CenterXPx;
    public float Ai005SquidCenterYPx => _ai005SquidState.CenterYPx;
    public float Ai005SquidVelocityXPx => _ai005SquidState.VelocityXPx;
    public float Ai005SquidVelocityYScreenPx => _ai005SquidState.VelocityYScreenPx;
    public float Ai005SquidRotationRadians => _ai005SquidState.Rotation;
    public int Ai005SquidDirection => _ai005SquidState.Direction;
    public int Ai005SquidSpriteDirection => _ai005SquidState.SpriteDirection;
    public int Ai005SquidTicksProcessed { get; private set; }
    public bool Ai005SquidDayDespawnRequested => _ai005SquidDayDespawnRequested;

    private void InitializeAi005Squid(Vector3 worldPos)
    {
        _ai005SquidActive = NpcId == 619;
        if (!_ai005SquidActive) return;
        _ai005SquidState = new Ai005SquidState
        {
            CenterXPx = worldPos.X / Ai005SquidPixel,
            CenterYPx = -worldPos.Y / Ai005SquidPixel,
            VelocityXPx = 0f,
            VelocityYScreenPx = 0f,
            Ai0 = 0f,
            LocalAi0 = 0f,
            Alpha = Ai005SquidAlphaStart,
            Rotation = 0f,
            Direction = 1,
            SpriteDirection = 1,
        };
        _ai005SquidAnchorZ = worldPos.Z;
        _ai005SquidAccumulator = 0f;
        Ai005SquidTicksProcessed = 0;
        _ai005SquidJustHit = false;
        _ai005SquidCollideXPending = false;
        _ai005SquidCollideYPending = false;
        _ai005SquidDayDespawnRequested = false;
        var target = _target ?? Player;
        if (target != null && GodotObject.IsInstanceValid(target))
        {
            _ai005SquidState.Direction = target.GlobalPosition.X >= worldPos.X ? 1 : -1;
            _ai005SquidState.SpriteDirection = _ai005SquidState.Direction;
        }
    }

    private Vector3 Ai005SquidPixelToWorld(float xPx, float yScreenPx) =>
        new(xPx * Ai005SquidPixel, -yScreenPx * Ai005SquidPixel,
            _ai005SquidAnchorZ);

    private void TickAi005BloodSquid(float dt)
    {
        if (!_ai005SquidActive || IsDead || dt <= 0f) return;
        _ai005SquidAccumulator += dt * 60f;
        int steps = (int)_ai005SquidAccumulator;
        if (steps <= 0) return;
        _ai005SquidAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi005SquidRuntimeTick();
        }
    }

    private void StepAi005SquidRuntimeTick()
    {
        var main = Player?.MainScene;
        var target = _target;
        bool targetAlive = target != null && GodotObject.IsInstanceValid(target) &&
            !(target is Player player && player.IsDead) &&
            !(target is Entity entity && entity.IsDead);
        Vector3 targetWorldCenter = targetAlive
            ? target!.GlobalPosition + Vector3.Up * 0.85f
            : GlobalPosition;
        float targetXPx = targetWorldCenter.X / Ai005SquidPixel;
        float targetYPx = -targetWorldCenter.Y / Ai005SquidPixel;
        float targetTopLeftYPx = targetYPx - Ai005SquidPlayerHalfHeightPx;
        float centerDistancePx = MathF.Sqrt(
            (targetXPx - _ai005SquidState.CenterXPx) * (targetXPx - _ai005SquidState.CenterXPx) +
            (targetYPx - _ai005SquidState.CenterYPx) * (targetYPx - _ai005SquidState.CenterYPx));
        bool dayTime = main?.DayCycleNode?.IsNight != true;
        bool wet = main?.FluidSystem?.GetFluidAt(GlobalPosition) != FluidType.None;
        bool canHit = true;
        var terrain = main?.Terrain;
        if (terrain != null)
        {
            using var tool = terrain.GetVoxelTool();
            if (tool != null)
                canHit = Ai117CanHitLine(tool, GlobalPosition, targetWorldCenter);
        }
        var ctx = new Ai005SquidContext
        {
            TargetAlive = targetAlive,
            PlayerDead = !targetAlive,
            TargetCenterXPx = targetXPx,
            TargetCenterYPx = targetYPx,
            TargetTopLeftYPx = targetTopLeftYPx,
            CenterDistancePx = centerDistancePx,
            FiringDistanceCheck = true,
            CanHit = canHit,
            JustHit = _ai005SquidJustHit,
            CollideX = _ai005SquidCollideXPending,
            CollideY = _ai005SquidCollideYPending,
            OldVelocityXPx = _ai005SquidCollideXPending
                ? _ai005SquidOldVxPending
                : _ai005SquidState.VelocityXPx,
            OldVelocityYScreenPx = _ai005SquidCollideYPending
                ? _ai005SquidOldVyPending
                : _ai005SquidState.VelocityYScreenPx,
            Wet = wet,
            DayTime = dayTime,
            ShotJitterX = GD.RandRange(-100, 100),
            ShotJitterY = GD.RandRange(-100, 100),
        };
        float oldCenterXPx = _ai005SquidState.CenterXPx;
        float oldCenterYPx = _ai005SquidState.CenterYPx;
        _ai005SquidState = StepAi005SquidState(_ai005SquidState, ctx,
            ref _ai005SquidEvents);
        _ai005SquidJustHit = false;
        Ai005SquidTicksProcessed++;

        if (_ai005SquidEvents.DayEncourageDespawn)
            _ai005SquidDayDespawnRequested = true;
        if (_ai005SquidEvents.SpawnDustBurst)
            SpawnDust(35, DustColor(NpcId), 1.5f, 0.08f);
        if (_ai005SquidEvents.TrailDust)
            SpawnDust(2, DustColor(NpcId), 1.0f, 0.07f);
        if (_ai005SquidEvents.ShotFired)
            FireAi005SquidShot(_ai005SquidEvents);

        // Approximate vanilla collideX/collideY using fixed-Z voxel box checks.
        _ai005SquidCollideXPending = false;
        _ai005SquidCollideYPending = false;
        if (terrain != null)
        {
            float savedVx = _ai005SquidState.VelocityXPx;
            float savedVy = _ai005SquidState.VelocityYScreenPx;
            if (Ai005SquidBoxSolidAt(terrain, _ai005SquidState.CenterXPx,
                    oldCenterYPx))
            {
                _ai005SquidState.CenterXPx = oldCenterXPx;
                _ai005SquidCollideXPending = true;
                _ai005SquidOldVxPending = savedVx;
            }
            if (Ai005SquidBoxSolidAt(terrain, _ai005SquidState.CenterXPx,
                    _ai005SquidState.CenterYPx))
            {
                _ai005SquidState.CenterYPx = oldCenterYPx;
                _ai005SquidCollideYPending = true;
                _ai005SquidOldVyPending = savedVy;
            }
        }

        GlobalPosition = Ai005SquidPixelToWorld(
            _ai005SquidState.CenterXPx, _ai005SquidState.CenterYPx);
        Velocity = new Vector3(
            _ai005SquidState.VelocityXPx * Ai005SquidPixel * 60f,
            -_ai005SquidState.VelocityYScreenPx * Ai005SquidPixel * 60f,
            0f);
        _model3d?.SetOpacity(Mathf.Clamp(1f - _ai005SquidState.Alpha / 255f, 0f, 1f));
    }

    private bool Ai005SquidBoxSolidAt(VoxelTerrain terrain,
        float centerXPx, float centerYPx)
    {
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 center = Ai005SquidPixelToWorld(centerXPx, centerYPx);
        Vector3 local = terrain.ToLocal(center);
        float halfW = Ai005SquidWidthPx * 0.5f * Ai005SquidPixel;
        float halfH = Ai005SquidHeightPx * 0.5f * Ai005SquidPixel;
        int minX = Mathf.FloorToInt(local.X - halfW + 0.0001f);
        int maxX = Mathf.FloorToInt(local.X + halfW - 0.0001f);
        int minY = Mathf.FloorToInt(local.Y - halfH + 0.0001f);
        int maxY = Mathf.FloorToInt(local.Y + halfH - 0.0001f);
        int minZ = Mathf.FloorToInt(local.Z - 0.2f);
        int maxZ = Mathf.FloorToInt(local.Z + 0.2f);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, z))))
                        return true;
        return false;
    }

    private void FireAi005SquidShot(Ai005SquidEvents events)
    {
        var main = Player?.MainScene;
        if (main == null || main.Network?.IsClient == true || ShotDamage <= 0) return;
        Vector3 origin = Ai005SquidPixelToWorld(
            events.ShotOriginXPx, events.ShotOriginYPx);
        Vector3 velocity = new(
            events.ShotVelocityXPx * Ai005SquidPixel * 60f,
            -events.ShotVelocityYScreenPx * Ai005SquidPixel * 60f, 0f);
        var proj = SpawnBloodProjectile("BloodSquidShot", "Projectile_811", origin,
            velocity, ShotDamage, 0.34f, 4.0f, new Color(0.96f, 0.16f, 0.24f), 0.024f);
        if (proj == null) return;
        AttackCount++;
        LastAttackName = "BloodShot";
        BloodShotsFiredCount++;
        SpawnDust(3, DustColor(NpcId), 1.5f, 0.08f);
    }

    public void SetAi005SquidStateForTest(float centerXPx, float centerYPx,
        float vxPx, float vyScreenPx, float alpha)
    {
        if (!_ai005SquidActive) return;
        _ai005SquidState.CenterXPx = centerXPx;
        _ai005SquidState.CenterYPx = centerYPx;
        _ai005SquidState.VelocityXPx = vxPx;
        _ai005SquidState.VelocityYScreenPx = vyScreenPx;
        _ai005SquidState.Alpha = alpha;
        _ai005SquidState.Ai0 = 0f;
        _ai005SquidState.LocalAi0 = 0f;
        _ai005SquidAccumulator = 0f;
    }

    public void SetAi005SquidLocalTimerForTest(float localAi0)
    {
        if (!_ai005SquidActive) return;
        _ai005SquidState.LocalAi0 = localAi0;
        _ai005SquidAccumulator = 0f;
    }

    public void AdvanceAi005SquidForTest(int ticks)
    {
        if (!_ai005SquidActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi005SquidRuntimeTick();
        }
    }
}
