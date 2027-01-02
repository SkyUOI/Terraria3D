using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 69 Antlion (NPC.cs SetDefaults 7650-7662, AI_019 20639-20758).
/// Aims a 12 px/tick sand ball at a target above it (directionY &lt; 0), clamps
/// rotation to +/-0.8 and only fires when rotation stays within (-1.2, 1.2);
/// ai[0] is a 200-tick cooldown, playing Item_5 at 200 and spawning Projectile
/// 31 (damage 10) when the cooldown reaches 0 with line of sight/range.
/// When solid tiles overlap its feet cell it disables gravity/collision and
/// rises 0.2 px/tick; otherwise gravity applies.
/// </summary>
public partial class Enemy
{
    public const float AntlionPixel = 0.03125f;
    public const float AntlionProjectileSpeedPx = 12f;
    public const int AntlionProjectileDamage = 10;
    public const float AntlionCooldownTicks = 200f;
    public const float AntlionHoverSpeedPx = 0.2f;
    public const float AntlionWidthPx = 24f;
    public const float AntlionHeightPx = 24f;
    public const float AntlionFireConeRadians = 1.2f;
    public const float AntlionRotationClampRadians = 0.8f;
    public const float AntlionMaxFireDistancePx = 900f;
    public const float AntlionFiringHalfWidthPx = 910f;
    public const float AntlionFiringHalfHeightPx = 550f;
    public const float AntlionPlayerHalfHeightPx = 21f;
    public const float AntlionSandBallGravityPx = 0.2f;

    public struct Ai019State
    {
        public float Ai0;
        public float RotationRadians;
        public float VelocityXPx;
        public Vector3 AimVelocityPx;
        public bool AimInCone;
        public bool FireThisTick;
        public bool PlaySoundThisTick;
    }

    private bool _antlionActive;
    private Ai019State _antlionState;
    private float _antlionTickAccumulator;
    private bool _antlionHovering;

    public bool IsAntlion => _antlionActive;
    public Ai019State AntlionSnapshot => _antlionState;
    public float AntlionAi0 => _antlionState.Ai0;
    public float AntlionRotationRadians => _antlionState.RotationRadians;
    public bool AntlionAimInCone => _antlionState.AimInCone;
    public bool AntlionHovering => _antlionHovering;
    public int AntlionShotsFired { get; private set; }
    public int AntlionSoundCount { get; private set; }
    public Vector3 AntlionLastAimVelocityPx { get; private set; }

    private void ConfigureAntlion()
    {
        _antlionActive = TypeId == "Antlion";
        if (!_antlionActive) return;
        _antlionState = default;
        _antlionTickAccumulator = 0f;
        _antlionHovering = false;
        AntlionShotsFired = 0;
        AntlionSoundCount = 0;
        AntlionLastAimVelocityPx = Vector3.Zero;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>Vanilla AI_GlobalFiringDistanceCheck (NPC.cs 47267-47273): 1920x1200
    /// view inflated by -50 = 910x550 half extents around target center; 2D X mapped
    /// to horizontal XZ radius and Y preserved.</summary>
    public static bool AntlionInFiringDistancePx(Vector3 shootMinusTargetPx)
    {
        float horizontal = new Vector2(shootMinusTargetPx.X, shootMinusTargetPx.Z).Length();
        return horizontal < AntlionFiringHalfWidthPx &&
            Mathf.Abs(shootMinusTargetPx.Y) < AntlionFiringHalfHeightPx;
    }

    /// <summary>One fixed 60 Hz AI_019 Antlion tick (pure).</summary>
    public static Ai019State StepAi019State(Ai019State state, Vector3 toTargetPx,
        bool targetValid, bool targetAbove, bool canHit, bool inFiringRange)
    {
        state.FireThisTick = false;
        state.PlaySoundThisTick = false;
        float dx = toTargetPx.X;
        float dyDown = -toTargetPx.Y;
        float length = Mathf.Sqrt(dx * dx + dyDown * dyDown);
        float aimX = 0f;
        float aimYDown = 0f;
        if (length > 0.0001f)
        {
            aimX = dx / length * AntlionProjectileSpeedPx;
            aimYDown = dyDown / length * AntlionProjectileSpeedPx;
        }
        state.AimVelocityPx = new Vector3(aimX, -aimYDown, 0f);
        state.AimInCone = false;

        if (targetAbove)
        {
            state.RotationRadians = Mathf.Atan2(aimYDown, aimX) + Mathf.Pi / 2f;
            state.AimInCone = targetValid &&
                state.RotationRadians > -AntlionFireConeRadians &&
                state.RotationRadians < AntlionFireConeRadians;
            state.RotationRadians = Mathf.Clamp(
                state.RotationRadians, -AntlionRotationClampRadians, AntlionRotationClampRadians);
            // Vanilla velocity.X damp/snap resolves to 0 while aiming upward.
            state.VelocityXPx = 0f;
        }

        if (state.Ai0 > 0f)
        {
            if (state.Ai0 == AntlionCooldownTicks)
                state.PlaySoundThisTick = true;
            state.Ai0 -= 1f;
        }

        if (state.Ai0 == 0f && state.AimInCone && canHit && inFiringRange)
        {
            state.FireThisTick = true;
            state.Ai0 = AntlionCooldownTicks;
        }
        return state;
    }

    private bool AntlionCanHit(Vector3 from, Vector3 to)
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

    private bool AntlionFeetOverlapSolid()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        float halfHeight = AntlionHeightPx * 0.5f * AntlionPixel;
        float halfWidth = AntlionWidthPx * 0.5f * AntlionPixel;
        Vector3 feet = GlobalPosition - Vector3.Up * (halfHeight + 0.01f);
        for (int i = -1; i <= 1; i++)
        {
            Vector3 sample = feet + Vector3.Right * (i * halfWidth);
            Vector3I cell = FluidSystem.WorldToCell(sample);
            if (Blocks.IsSolidModel((int)tool.GetVoxel(cell)))
                return true;
        }
        return false;
    }

    private void TickAi019Antlion(float dt)
    {
        if (!_antlionActive || IsDead || dt <= 0f) return;
        _antlionTickAccumulator += dt * 60f;
        int steps = (int)_antlionTickAccumulator;
        if (steps <= 0) return;
        _antlionTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi019RuntimeTick();
            _antlionHovering = AntlionFeetOverlapSolid();
            if (_antlionHovering)
                GlobalPosition += Vector3.Up * (AntlionHoverSpeedPx * AntlionPixel);
        }
    }

    private void StepAi019RuntimeTick()
    {
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 toTargetPx = Vector3.Zero;
        bool canHit = false;
        bool inRange = false;
        bool targetAbove = false;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            // Vanilla aim uses player.position.Y (player top) with Center.X.
            Vector3 targetTop = targetCenter + Vector3.Up *
                (AntlionPlayerHalfHeightPx * AntlionPixel);
            toTargetPx = (targetTop - GlobalPosition) / AntlionPixel;
            targetAbove = toTargetPx.Y > 0f;
            Vector3 deltaShootFromTargetPx = (GlobalPosition - targetCenter) / AntlionPixel;
            inRange = AntlionInFiringDistancePx(deltaShootFromTargetPx);
            canHit = AntlionCanHit(GlobalPosition, targetCenter);
        }
        _antlionState = StepAi019State(_antlionState, toTargetPx, targetValid,
            targetAbove, canHit, inRange);
        if (_antlionState.PlaySoundThisTick)
        {
            AntlionSoundCount++;
            SoundManager.PlayLegacyNamedCue("Item_5");
        }
        if (_antlionState.FireThisTick)
            SpawnAntlionSandBall(target);
    }

    private void SpawnAntlionSandBall(Player? target)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        float scale = AntlionPixel * 60f;
        Vector3 velocityWorld = _antlionState.AimVelocityPx * scale;
        var projectile = spawner.SpawnHostileProjectile(
            GlobalPosition,
            velocityWorld,
            new Color(0.82f, 0.74f, 0.55f),
            AntlionProjectileDamage,
            0.22f,
            5f,
            target,
            "Projectile_31",
            1,
            0.03125f,
            8f,
            false,
            TypeId,
            this);
        if (projectile != null)
        {
            projectile.ArcGravity = AntlionSandBallGravityPx * AntlionPixel * 3600f;
            projectile.ArcGravityDelaySeconds = 0f;
            AntlionShotsFired++;
            AntlionLastAimVelocityPx = _antlionState.AimVelocityPx;
        }
    }

    public void ResetAi019StateForTest()
    {
        _antlionState = default;
        _antlionTickAccumulator = 0f;
        _antlionHovering = false;
        AntlionShotsFired = 0;
        AntlionSoundCount = 0;
        AntlionLastAimVelocityPx = Vector3.Zero;
    }

    public void AdvanceAi019ForTest(int ticks)
    {
        if (!_antlionActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepAi019RuntimeTick();
        }
    }
}
