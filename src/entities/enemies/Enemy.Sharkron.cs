using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 372 Sharkron / NPC 373 Sharkron2 (NPC.cs SetDefaults
/// 11428-11455, AI_071 29465-29563). noTileCollide/noGravity flying charge:
/// 90 ticks rising/emerging (type 373 wobbles on X with ai[2] width and fades
/// alpha -6/tick); then ai[0]=1, launches toward the player at 16 px/tick with
/// SoundID.NPCDeath19; flight fades alpha -60/tick, crashes into solid tiles,
/// and after ai[1]>=60 takes 0.3 px/tick gravity capped at 10 px/tick.
/// </summary>
public partial class Enemy
{
    public const float SharkronPixel = 0.03125f;
    public const float SharkronRiseTicks = 90f;
    public const float SharkronLaunchSpeedPx = 16f;
    public const float SharkronWobblePhaseStep = Mathf.Pi / 30f;
    public const float SharkronVariant2RiseAlphaStep = 6f;
    public const float SharkronSolidAlphaStep = 15f;
    public const float SharkronSolidAlphaMin = 150f;
    public const float SharkronFlightAlphaStep = 60f;
    public const float SharkronGravityPx = 0.3f;
    public const float SharkronMaxFallSpeedPx = 10f;
    public const float SharkronGravityStartTicks = 60f;
    public const float SharkronVariant2DefaultWidthPx = 150f;
    public const float SharkronVariant2DefaultAi3 = -1.5f;
    public const float SharkronHalfWidthPx372 = 60f;
    public const float SharkronHalfWidthPx373 = 50f;
    public const float SharkronHalfHeightPx = 12f;

    public struct SharkronState
    {
        public float Ai0;              // 0 rising, 1 launched charge
        public float Ai1;              // rise counter / post-launch age
        public float Ai2;              // type 373 wobble width in pixels
        public float Ai3;              // vanilla velocity.Y seed (Terraria Y-down)
        public float LocalAi1;         // type 373 wobble phase index
        public float Alpha;            // vanilla NPC alpha 0 opaque .. 255 invisible
        public float Direction;        // vanilla direction (-1/1)
        public float SpriteDirection;  // vanilla spriteDirection
        public Vector3 VelocityPx;     // Godot X/Y-up/Z pixels per tick
        public Vector3 PositionDeltaPx; // direct AI position offset this tick
        public float RotationRadians;
        public bool LaunchedThisTick;
        public bool CrashedThisTick;
        public bool Invulnerable;
    }

    private bool _sharkronActive;
    private SharkronState _sharkronState;
    private float _sharkronTickAccumulator;
    private bool _sharkronLaunchSoundPlayed;
    private bool _sharkronCrashDeath;

    public bool IsSharkron => _sharkronActive;
    public SharkronState SharkronSnapshot => _sharkronState;
    public float SharkronAi0 => _sharkronState.Ai0;
    public float SharkronAi1 => _sharkronState.Ai1;
    public float SharkronAi2WidthPx => _sharkronState.Ai2;
    public float SharkronAi3 => _sharkronState.Ai3;
    public float SharkronAlpha => _sharkronState.Alpha;
    public Vector3 SharkronVelocityPx => _sharkronState.VelocityPx;
    public float SharkronRotationRadians => _sharkronState.RotationRadians;
    public bool SharkronLaunched => _sharkronState.Ai0 >= 1f;
    public int SharkronLaunchSoundCount { get; private set; }
    public float SharkronVisualOpacity =>
        Mathf.Clamp(1f - _sharkronState.Alpha / 255f, 0f, 1f);
    public bool SharkronCrashDeath => _sharkronCrashDeath;

    private void ConfigureSharkron()
    {
        _sharkronActive = TypeId is "Sharkron" or "Sharkron2";
        if (!_sharkronActive) return;
        bool variant2 = TypeId == "Sharkron2";
        _sharkronState = new SharkronState
        {
            Ai2 = variant2 ? SharkronVariant2DefaultWidthPx : 0f,
            Ai3 = variant2 ? SharkronVariant2DefaultAi3 : 0f,
            Alpha = 255f,
            Direction = 1f,
            SpriteDirection = 1f,
        };
        _sharkronTickAccumulator = 0f;
        _sharkronLaunchSoundPlayed = false;
        _sharkronCrashDeath = false;
        DamageImmune = false;
        IsFlying = true;
        CollisionMask = 0;
        if (Health != null)
            Health.KnockbackResistance = 1f; // vanilla knockBackResist = 0
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
        ApplySharkronVisualAlpha();
    }

    private void ApplySharkronVisualAlpha()
    {
        if (!_sharkronActive) return;
        float transparency = 1f - SharkronVisualOpacity;
        _model3d?.SetOpacity(SharkronVisualOpacity);
        var quad = GetNodeOrNull<Hd2dSprite>("Hd2dSprite")?.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        if (quad != null)
            quad.Transparency = transparency;
    }

    /// <summary>One fixed 60 Hz AI_071 tick (pure; collisions provided by runtime).</summary>
    public static SharkronState StepSharkronState(SharkronState state, bool variant2,
        Vector3 toTargetPx, bool targetValid, bool solidOverlap)
    {
        state.LaunchedThisTick = false;
        state.CrashedThisTick = false;
        state.PositionDeltaPx = Vector3.Zero;
        if (!targetValid)
            state.Direction = 1f;

        if (state.Ai0 == 0f)
        {
            state.Ai1 += 1f;
            state.VelocityPx.Y = -state.Ai3; // Terraria Y-down -> Godot Y-up
            if (variant2)
            {
                float width = state.Ai2;
                float before = (Mathf.Cos(SharkronWobblePhaseStep * state.LocalAi1) - 0.5f) * width;
                state.LocalAi1 += 1f;
                float after = (Mathf.Cos(SharkronWobblePhaseStep * state.LocalAi1) - 0.5f) * width;
                state.PositionDeltaPx.X = (before - after) * state.Direction;
                float cosine = Mathf.Cos(SharkronWobblePhaseStep * state.LocalAi1) - 0.5f;
                if (Mathf.Abs(cosine) > 0.25f)
                    state.SpriteDirection = cosine >= 0f ? -1f : 1f;
                state.RotationRadians = Mathf.Clamp(
                    -state.VelocityPx.Y * state.SpriteDirection * 0.1f, -0.2f, 0.2f);
                state.Alpha = Mathf.Max(0f, state.Alpha - SharkronVariant2RiseAlphaStep);
            }

            if (state.Ai1 >= SharkronRiseTicks)
            {
                state.Ai0 = 1f;
                state.Ai1 = solidOverlap ? 0f : 1f;
                state.LaunchedThisTick = true;
                state.SpriteDirection = state.Direction;
                Vector3 dir = new(state.Direction, 0f, 0f);
                if (targetValid)
                {
                    float length = toTargetPx.Length();
                    if (length > 0.0001f)
                        dir = toTargetPx / length;
                }
                state.VelocityPx = dir * SharkronLaunchSpeedPx;
                state.RotationRadians = Mathf.Atan2(-state.VelocityPx.Y, state.VelocityPx.X);
                if (state.Direction < 0f)
                    state.RotationRadians += Mathf.Pi;
            }
            // NPC.cs 29484: dontTakeDamage=true while rising, including the
            // launch tick; flight clears it below once ai[1] >= 1.
            state.Invulnerable = true;
            return state;
        }

        if (state.Ai0 != 1f)
            return state;

        if (!solidOverlap)
        {
            if (state.Ai1 < 1f)
                state.Ai1 = 1f;
        }
        else
        {
            state.Alpha = Mathf.Max(SharkronSolidAlphaMin, state.Alpha - SharkronSolidAlphaStep);
        }

        if (state.Ai1 >= 1f)
        {
            state.Alpha = Mathf.Max(0f, state.Alpha - SharkronFlightAlphaStep);
            // NPC.cs 29548: dontTakeDamage=false once flight counter reaches 1.
            state.Invulnerable = false;
            state.Ai1 += 1f;
            if (solidOverlap)
            {
                state.CrashedThisTick = true;
                return state;
            }
        }

        if (state.Ai1 >= SharkronGravityStartTicks)
            state.VelocityPx.Y = Mathf.Max(
                -SharkronMaxFallSpeedPx, state.VelocityPx.Y - SharkronGravityPx);

        state.RotationRadians = Mathf.Atan2(-state.VelocityPx.Y, state.VelocityPx.X);
        if (state.Direction < 0f)
            state.RotationRadians += Mathf.Pi;
        return state;
    }

    private bool SharkronBoxOverlapsSolid()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        bool variant2 = TypeId == "Sharkron2";
        float halfWidth = (variant2 ? SharkronHalfWidthPx373 : SharkronHalfWidthPx372) * SharkronPixel;
        float halfHeight = SharkronHalfHeightPx * SharkronPixel;
        float[] horizontal = [-0.85f, 0f, 0.85f];
        float[] vertical = [-0.85f, 0f, 0.85f];
        foreach (float ox in horizontal)
        {
            foreach (float oy in vertical)
            {
                foreach (float oz in horizontal)
                {
                    Vector3 sample = GlobalPosition + new Vector3(
                        ox * halfWidth, oy * halfHeight, oz * halfWidth);
                    Vector3I cell = FluidSystem.WorldToCell(sample);
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(cell)))
                        return true;
                }
            }
        }
        return false;
    }

    private void EnsureSharkronLaunchSound()
    {
        if (_sharkronLaunchSoundPlayed) return;
        _sharkronLaunchSoundPlayed = true;
        SharkronLaunchSoundCount++;
        SoundManager.PlayNpcKill(19, GlobalPosition);
    }

    private void TickSharkron(float dt)
    {
        if (!_sharkronActive || IsDead || dt <= 0f) return;
        _sharkronTickAccumulator += dt * 60f;
        int steps = (int)_sharkronTickAccumulator;
        if (steps <= 0) return;
        _sharkronTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepSharkronTick();
        }
    }

    private void StepSharkronTick()
    {
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 toTargetPx = Vector3.Zero;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.85f;
            toTargetPx = (targetCenter - GlobalPosition) / SharkronPixel;
        }
        bool solidOverlap = SharkronBoxOverlapsSolid();
        _sharkronState = StepSharkronState(_sharkronState, TypeId == "Sharkron2",
            toTargetPx, targetValid, solidOverlap);
        DamageImmune = _sharkronState.Invulnerable;
        _model3d?.SetRollRadians(-_sharkronState.RotationRadians);

        if (_sharkronState.PositionDeltaPx.X != 0f)
            GlobalPosition += Vector3.Right * (_sharkronState.PositionDeltaPx.X * SharkronPixel);
        if (_sharkronState.LaunchedThisTick)
            EnsureSharkronLaunchSound();
        if (_sharkronState.CrashedThisTick)
        {
            _sharkronCrashDeath = true;
            SoundManager.PlayNpcKill(1, GlobalPosition);
            ApplySharkronVisualAlpha();
            Health?.Kill();
            return;
        }
        GlobalPosition += _sharkronState.VelocityPx * SharkronPixel;
        ApplySharkronVisualAlpha();
    }

    public void ResetSharkronStateForTest()
    {
        bool variant2 = TypeId == "Sharkron2";
        _sharkronState = new SharkronState
        {
            Ai2 = variant2 ? SharkronVariant2DefaultWidthPx : 0f,
            Ai3 = variant2 ? SharkronVariant2DefaultAi3 : 0f,
            Alpha = 255f,
            Direction = 1f,
            SpriteDirection = 1f,
        };
        _sharkronTickAccumulator = 0f;
        _sharkronLaunchSoundPlayed = false;
        _sharkronCrashDeath = false;
        DamageImmune = false;
        _model3d?.SetRollRadians(0f);
        ApplySharkronVisualAlpha();
    }

    public void SetSharkronStateForTest(float ai0, float ai1, float ai2, float ai3,
        float alpha, float direction = 1f)
    {
        _sharkronState.Ai0 = ai0;
        _sharkronState.Ai1 = ai1;
        _sharkronState.Ai2 = ai2;
        _sharkronState.Ai3 = ai3;
        _sharkronState.Alpha = Mathf.Clamp(alpha, 0f, 255f);
        _sharkronState.Direction = direction;
        ApplySharkronVisualAlpha();
    }

    public void SetSharkronVelocityForTest(Vector3 velocityPx)
    {
        _sharkronState.VelocityPx = velocityPx;
    }

    /// <summary>Apply vanilla parent projectile context (ai[2] wobble width, ai[3], initial velocity)
    /// to a freshly spawned Sharkron/Sharkron2 without altering its rise phase counters.</summary>
    public void ConfigureSharkronSpawnContext(float ai2WidthPx, float ai3, Vector3 initialVelocityPx)
    {
        if (!_sharkronActive) return;
        _sharkronState.Ai2 = ai2WidthPx;
        _sharkronState.Ai3 = ai3;
        _sharkronState.VelocityPx = initialVelocityPx;
        _sharkronState.SpriteDirection = _sharkronState.Direction;
    }

    public void SetSharkronLocalAi1ForTest(float localAi1)
    {
        _sharkronState.LocalAi1 = localAi1;
    }

    public void AdvanceSharkronForTest(int ticks)
    {
        if (!_sharkronActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepSharkronTick();
        }
    }
}
