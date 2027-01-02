using Godot;
using Terraria3D.audio;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 250 Angry Nimbus (NPC.cs SetDefaults 10023-10033, AI_049
/// 26592-26642). noGravity cloud that steers toward the player center 200 px
/// above with 4 px/tick max speed and 0.25 px/tick acceleration (reversing
/// direction gets the extra double step). While horizontally overlapping the
/// player, above the player, and in line of sight, ai[0] counts >8 then fires
/// Projectile 264 Rain Nimbus (damage 20, downward velocity 5 px/tick with
/// extraUpdates=1 => 10 px/tick, timeLeft 120 / 2 updates = 1 s).
/// </summary>
public partial class Enemy
{
    public const float AngryNimbusPixel = 0.03125f;
    public const float AngryNimbusMaxSpeedPx = 4f;
    public const float AngryNimbusAccelPx = 0.25f;
    public const float AngryNimbusStopDistancePx = 20f;
    public const float AngryNimbusTargetAbovePlayerPx = 200f;
    public const float AngryNimbusHalfWidthPx = 17f;
    public const float AngryNimbusHalfHeightPx = 13f;
    public const float AngryNimbusPlayerHalfWidthPx = 10f;
    public const float AngryNimbusPlayerHalfHeightPx = 21f;
    public const float AngryNimbusAttackThreshold = 8f;
    public const float AngryNimbusSpawnOffsetMinPx = -7f;
    public const float AngryNimbusSpawnOffsetMaxPx = 6f;
    public const float AngryNimbusBottomOffsetPx = 4f;
    public const float AngryNimbusProjectileSpeedPx = 5f;
    public const int AngryNimbusProjectileExtraUpdates = 1;
    public const int AngryNimbusProjectileDamage = 20;
    public const float AngryNimbusProjectileLifeTicks = 120f;

    public struct AngryNimbusState
    {
        public float AttackCounter;     // vanilla ai[0]
        public Vector3 VelocityPx;      // Godot axes, pixels per tick (Y up)
        public bool FireProjectileThisTick;
    }

    private bool _angryNimbusActive;
    private AngryNimbusState _angryNimbusState;
    private float _angryNimbusTickAccumulator;

    public bool IsAngryNimbus => _angryNimbusActive;
    public float AngryNimbusAttackCounter => _angryNimbusState.AttackCounter;
    public Vector3 AngryNimbusVelocityPx => _angryNimbusState.VelocityPx;
    public int AngryNimbusShotsFired { get; private set; }
    public Vector3 AngryNimbusLastShotOrigin { get; private set; }
    public Vector3 AngryNimbusLastShotVelocityWorld { get; private set; }
    public int AngryNimbusAmbientSoundCount { get; private set; }
    public int AngryNimbusLastAmbientSoundStyle { get; private set; }

    /// <summary>Test hook: -1 uses vanilla 1/700 roll; 0..699 forces the idle sound roll.</summary>
    public int AngryNimbusAmbientSoundRollOverride { get; set; } = -1;

    private void ConfigureAngryNimbus()
    {
        _angryNimbusActive = true;
        _angryNimbusState = default;
        _angryNimbusTickAccumulator = 0f;
        AngryNimbusShotsFired = 0;
        AngryNimbusLastShotOrigin = Vector3.Zero;
        AngryNimbusLastShotVelocityWorld = Vector3.Zero;
        AngryNimbusAmbientSoundCount = 0;
        AngryNimbusLastAmbientSoundStyle = 0;
        AngryNimbusAmbientSoundRollOverride = -1;
        IsFlying = true;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float SteerAngryNimbusAxis(float velocity, float target, float accel)
    {
        if (velocity < target)
        {
            velocity += accel;
            if (velocity < 0f && target > 0f)
                velocity += accel * 2f;
        }
        else if (velocity > target)
        {
            velocity -= accel;
            if (velocity > 0f && target < 0f)
                velocity -= accel * 2f;
        }
        return velocity;
    }

    /// <summary>One fixed 60 Hz AI_049 tick (no gravity; collision handled by runtime).</summary>
    public static AngryNimbusState StepAngryNimbusState(AngryNimbusState state,
        Vector3 toNimbusTargetPx, bool overlapAndAbovePlayer, bool canHitTarget)
    {
        state.FireProjectileThisTick = false;
        float distance = toNimbusTargetPx.Length();
        Vector3 desired;
        if (distance < AngryNimbusStopDistancePx)
            desired = state.VelocityPx;
        else
            desired = toNimbusTargetPx / distance * AngryNimbusMaxSpeedPx;
        state.VelocityPx.X = SteerAngryNimbusAxis(state.VelocityPx.X, desired.X,
            AngryNimbusAccelPx);
        state.VelocityPx.Y = SteerAngryNimbusAxis(state.VelocityPx.Y, desired.Y,
            AngryNimbusAccelPx);
        state.VelocityPx.Z = SteerAngryNimbusAxis(state.VelocityPx.Z, desired.Z,
            AngryNimbusAccelPx);
        if (overlapAndAbovePlayer && canHitTarget)
        {
            state.AttackCounter += 1f;
            if (state.AttackCounter > AngryNimbusAttackThreshold)
            {
                state.AttackCounter = 0f;
                state.FireProjectileThisTick = true;
            }
        }
        return state;
    }

    private bool AngryNimbusCanHit(Vector3 from, Vector3 to)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private static bool AngryNimbusOverlapsAbove(Vector3 toTargetPx)
    {
        float reach = AngryNimbusHalfWidthPx + AngryNimbusPlayerHalfWidthPx;
        if (Mathf.Abs(toTargetPx.X) >= reach) return false;
        if (Mathf.Abs(toTargetPx.Z) >= reach) return false;
        return toTargetPx.Y < -(AngryNimbusHalfHeightPx + AngryNimbusPlayerHalfHeightPx);
    }

    private void SpawnAngryNimbusRain(Player target)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        float offsetX = GD.RandRange(
            (int)AngryNimbusSpawnOffsetMinPx, (int)AngryNimbusSpawnOffsetMaxPx);
        Vector3 origin = GlobalPosition + new Vector3(
            offsetX * AngryNimbusPixel,
            -(AngryNimbusHalfHeightPx + AngryNimbusBottomOffsetPx) * AngryNimbusPixel,
            0f);
        float speedWorld = AngryNimbusProjectileSpeedPx *
            (AngryNimbusProjectileExtraUpdates + 1) * AngryNimbusPixel * 60f;
        Vector3 velocityWorld = Vector3.Down * speedWorld;
        float lifeSeconds = AngryNimbusProjectileLifeTicks /
            (AngryNimbusProjectileExtraUpdates + 1) / 60f;
        spawner.SpawnHostileProjectile(origin, velocityWorld,
            new Color(0.55f, 0.68f, 0.9f), AngryNimbusProjectileDamage,
            0.2f, lifeSeconds, target, "Projectile_264", 1, AngryNimbusPixel,
            8f, false, TypeId, this);
        AngryNimbusShotsFired++;
        AngryNimbusLastShotOrigin = origin;
        AngryNimbusLastShotVelocityWorld = velocityWorld;
    }

    private void TickAngryNimbus(float dt)
    {
        if (!_angryNimbusActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        _angryNimbusTickAccumulator += dt * 60f;
        int steps = (int)_angryNimbusTickAccumulator;
        if (steps <= 0) return;
        _angryNimbusTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAngryNimbusTick(target);
        }
    }

    private void StepAngryNimbusTick(Player target)
    {
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / AngryNimbusPixel;
        Vector3 nimbusTarget = targetCenter +
            Vector3.Up * (AngryNimbusTargetAbovePlayerPx * AngryNimbusPixel);
        Vector3 toNimbusTargetPx = (nimbusTarget - GlobalPosition) / AngryNimbusPixel;
        bool overlapAbove = AngryNimbusOverlapsAbove(toTargetPx);
        bool canHit = overlapAbove && AngryNimbusCanHit(GlobalPosition, targetCenter);
        _angryNimbusState = StepAngryNimbusState(_angryNimbusState,
            toNimbusTargetPx, overlapAbove, canHit);
        if (_angryNimbusState.FireProjectileThisTick)
            SpawnAngryNimbusRain(target);
        // NPC.cs 75711-75712: 1/700 idle legacy (29, 41..43) ambient cue.
        bool ambientRoll = AngryNimbusAmbientSoundRollOverride >= 0
            ? AngryNimbusAmbientSoundRollOverride == 0
            : GD.RandRange(0, 699) == 0;
        if (ambientRoll)
        {
            AngryNimbusAmbientSoundCount++;
            AngryNimbusLastAmbientSoundStyle = GD.RandRange(41, 43);
            SoundManager.Instance?.PlayLegacy(29, AngryNimbusLastAmbientSoundStyle,
                GlobalPosition);
        }

        Vector3 motion = _angryNimbusState.VelocityPx * AngryNimbusPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f)
        {
            if (_angryNimbusState.VelocityPx.Y < 0f)
                _angryNimbusState.VelocityPx.Y = 0f;
        }
        else if (normal.Y < -0.5f)
        {
            if (_angryNimbusState.VelocityPx.Y > 0f)
                _angryNimbusState.VelocityPx.Y = 0f;
        }
        else
        {
            Vector3 flatNormal = new(normal.X, 0f, normal.Z);
            if (flatNormal.LengthSquared() > 0.0001f)
            {
                flatNormal = flatNormal.Normalized();
                float into = _angryNimbusState.VelocityPx.X * flatNormal.X +
                    _angryNimbusState.VelocityPx.Z * flatNormal.Z;
                if (into < 0f)
                {
                    _angryNimbusState.VelocityPx.X -= into * flatNormal.X;
                    _angryNimbusState.VelocityPx.Z -= into * flatNormal.Z;
                }
            }
        }
    }

    public void ResetAngryNimbusStateForTest()
    {
        _angryNimbusState = default;
        _angryNimbusTickAccumulator = 0f;
        AngryNimbusAmbientSoundRollOverride = -1;
        AngryNimbusAmbientSoundCount = 0;
        AngryNimbusLastAmbientSoundStyle = 0;
    }

    public void SetAngryNimbusVelocityForTest(Vector3 velocityPx) =>
        _angryNimbusState.VelocityPx = velocityPx;

    public void SetAngryNimbusAttackCounterForTest(float counter) =>
        _angryNimbusState.AttackCounter = counter;

    public void AdvanceAngryNimbusForTest(int ticks)
    {
        if (!_angryNimbusActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepAngryNimbusTick(target);
        }
    }
}
