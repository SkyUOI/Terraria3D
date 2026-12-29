using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 43 Man Eater and NPC 56 Snatcher (NPC.cs SetDefaults aiStyle 13,
/// AI block at NPC.cs 19253-19370). Anchored noGravity/noTileCollide plants pull
/// their head toward the player up to a clamped reach and spring back to the
/// anchor. 1 px = 0.03125 world units, fixed 60 Hz ticks, X/Y/Z componentwise.
/// </summary>
public partial class Enemy
{
    public const float JunglePlantPixel = 0.03125f;
    public const float JunglePlantAccelPxPerTick = 0.035f;
    public const float JunglePlantRangeExtendPhase = 300f;
    public const float JunglePlantRangeResetPhase = 450f;
    public const float ManEaterBaseRangePx = 250f;
    public const float ManEaterGoodWorldRangePx = 350f;
    public const float SnatcherRangePx = 150f;
    public const float ClingerRangePx = 175f;
    public const float AngryTrapperRangePx = 500f;
    public const float AngryTrapperAccelPxPerTick = 0.05f;
    public const float FungiBulbRangePx = 100f;
    public const float GiantFungiBulbRangePx = 350f;
    public const float GiantFungiBulbAccelPxPerTick = 0.15f;
    public const float ManEaterMaxSpeed = 3f;
    public const float ManEaterGoodWorldMaxSpeed = 3.5f;
    public const float SnatcherMaxSpeed = 2f;
    public const float ClingerMaxSpeed = 2f;
    public const float AngryTrapperMaxSpeed = 4f;
    public const float FungiBulbMaxSpeed = 2f;
    public const float ClingerShotIntervalTicks = 120f;
    public const float ClingerRetryTicks = 100f;
    public const int ClingerProjectileDamage = 22;
    public const float ClingerProjectileSpeedPxPerTick = 10f;
    public const float GiantFungiBulbSporeIntervalTicks = 150f;
    public const float GiantFungiBulbRetryTicks = 130f;
    public const float GiantFungiBulbSporeSpeedPxPerTick = 14f;

    public struct JunglePlantState
    {
        public float Phase;                // vanilla ai[2]
        public Vector3 VelocityPxPerTick;  // vanilla velocity in pixels/tick
    }

    private bool _junglePlantActive;
    private bool _manEater;
    private string _junglePlantTypeId = string.Empty;
    private Vector3 _junglePlantAnchor;
    private JunglePlantState _junglePlantState;
    private float _junglePlantTickAccumulator;
    private float _junglePlantShotCounter;

    public bool IsJunglePlant => _junglePlantActive;
    public bool IsManEater => _manEater;
    public float JunglePlantPhase => _junglePlantState.Phase;
    public float JunglePlantShotCounter => _junglePlantShotCounter;
    public int JunglePlantShotsFired { get; private set; }
    public int JunglePlantSporesSpawned { get; private set; }
    public Vector3 JunglePlantVelocityPxPerTick => _junglePlantState.VelocityPxPerTick;

    private void ConfigureJunglePlant()
    {
        _junglePlantActive = true;
        _manEater = TypeId == "ManEater";
        _junglePlantTypeId = TypeId;
        _junglePlantAnchor = GlobalPosition;
        _junglePlantState = default;
        _junglePlantTickAccumulator = 0f;
        _junglePlantShotCounter = 0f;
        JunglePlantShotsFired = 0;
        JunglePlantSporesSpawned = 0;
        // EntityRegistry keeps IsFlying=false for the plant's grounded registry classification
        // (asserted by existing tests); noGravity is emulated by gravity compensation in the
        // custom _PhysicsProcess hook and noTileCollide by CollisionMask=0.
        CollisionMask = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float ClampJunglePlantVelocity(float value, float maxSpeed) =>
        Mathf.Clamp(value, -maxSpeed, maxSpeed);

    /// <summary>
    /// One fixed 60 Hz vanilla AI_013 tick. Offsets are center offsets from the
    /// anchor in vanilla pixels (target offset clamped to range before springing).
    /// </summary>
    internal static JunglePlantState StepJunglePlantState(JunglePlantState state,
        Vector3 currentOffsetPx, Vector3 targetOffsetPx, float baseRangePx, float maxSpeed,
        float accel = JunglePlantAccelPxPerTick)
    {
        float range = baseRangePx;
        state.Phase += 1f;
        if (state.Phase > JunglePlantRangeExtendPhase)
        {
            range *= 1.3f;
            if (state.Phase > JunglePlantRangeResetPhase)
                state.Phase = 0f;
        }

        Vector3 desired = targetOffsetPx;
        float distance = desired.Length();
        if (distance > range && distance > 0.0001f)
            desired *= range / distance;

        if (currentOffsetPx.X < desired.X)
        {
            state.VelocityPxPerTick.X += accel;
            if (state.VelocityPxPerTick.X < 0f && desired.X > 0f)
                state.VelocityPxPerTick.X += accel * 1.5f;
        }
        else if (currentOffsetPx.X > desired.X)
        {
            state.VelocityPxPerTick.X -= accel;
            if (state.VelocityPxPerTick.X > 0f && desired.X < 0f)
                state.VelocityPxPerTick.X -= accel * 1.5f;
        }

        if (currentOffsetPx.Y < desired.Y)
        {
            state.VelocityPxPerTick.Y += accel;
            if (state.VelocityPxPerTick.Y < 0f && desired.Y > 0f)
                state.VelocityPxPerTick.Y += accel * 1.5f;
        }
        else if (currentOffsetPx.Y > desired.Y)
        {
            state.VelocityPxPerTick.Y -= accel;
            if (state.VelocityPxPerTick.Y > 0f && desired.Y < 0f)
                state.VelocityPxPerTick.Y -= accel * 1.5f;
        }

        if (currentOffsetPx.Z < desired.Z)
        {
            state.VelocityPxPerTick.Z += accel;
            if (state.VelocityPxPerTick.Z < 0f && desired.Z > 0f)
                state.VelocityPxPerTick.Z += accel * 1.5f;
        }
        else if (currentOffsetPx.Z > desired.Z)
        {
            state.VelocityPxPerTick.Z -= accel;
            if (state.VelocityPxPerTick.Z > 0f && desired.Z < 0f)
                state.VelocityPxPerTick.Z -= accel * 1.5f;
        }

        state.VelocityPxPerTick = new Vector3(
            ClampJunglePlantVelocity(state.VelocityPxPerTick.X, maxSpeed),
            ClampJunglePlantVelocity(state.VelocityPxPerTick.Y, maxSpeed),
            ClampJunglePlantVelocity(state.VelocityPxPerTick.Z, maxSpeed));
        return state;
    }

    private float JunglePlantBaseRange()
    {
        if (_junglePlantTypeId == "ManEater")
            return WorldPlan.GetGoodWorld ? ManEaterGoodWorldRangePx : ManEaterBaseRangePx;
        if (_junglePlantTypeId == "Clinger") return ClingerRangePx;
        if (_junglePlantTypeId == "AngryTrapper") return AngryTrapperRangePx;
        if (_junglePlantTypeId == "FungiBulb") return FungiBulbRangePx;
        if (_junglePlantTypeId == "GiantFungiBulb") return GiantFungiBulbRangePx;
        return SnatcherRangePx;
    }

    private float JunglePlantAcceleration()
    {
        if (_junglePlantTypeId == "AngryTrapper") return AngryTrapperAccelPxPerTick;
        if (_junglePlantTypeId == "GiantFungiBulb") return GiantFungiBulbAccelPxPerTick;
        return JunglePlantAccelPxPerTick;
    }

    private float JunglePlantMaxSpeed()
    {
        if (_junglePlantTypeId == "ManEater")
            return WorldPlan.GetGoodWorld ? ManEaterGoodWorldMaxSpeed : ManEaterMaxSpeed;
        if (_junglePlantTypeId == "Clinger") return ClingerMaxSpeed;
        if (_junglePlantTypeId == "AngryTrapper") return AngryTrapperMaxSpeed;
        if (_junglePlantTypeId == "FungiBulb") return FungiBulbMaxSpeed;
        if (_junglePlantTypeId == "GiantFungiBulb") return FungiBulbMaxSpeed;
        return SnatcherMaxSpeed;
    }

    private void TickJunglePlant(float dt)
    {
        if (!_junglePlantActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return;
        _junglePlantTickAccumulator += dt * 60f;
        int steps = (int)_junglePlantTickAccumulator;
        if (steps <= 0) return;
        _junglePlantTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
            StepJunglePlantTick(target);
    }

    private void StepJunglePlantTick(Player target)
    {
        Vector3 anchorCenter = _junglePlantAnchor + Vector3.Up * 0.6f;
        Vector3 center = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 currentOffsetPx = (center - anchorCenter) / JunglePlantPixel;
        Vector3 targetOffsetPx = (targetCenter - anchorCenter) / JunglePlantPixel;
        _junglePlantState = StepJunglePlantState(_junglePlantState, currentOffsetPx, targetOffsetPx,
            JunglePlantBaseRange(), JunglePlantMaxSpeed(), JunglePlantAcceleration());
        GlobalPosition += _junglePlantState.VelocityPxPerTick * JunglePlantPixel;

        if (_junglePlantTypeId == "Clinger")
        {
            _junglePlantShotCounter += 1f;
            if (_junglePlantShotCounter >= ClingerShotIntervalTicks)
                FireClingerVileSpit(target);
        }
        else if (_junglePlantTypeId == "GiantFungiBulb")
        {
            _junglePlantShotCounter += 1f;
            if (_junglePlantShotCounter >= GiantFungiBulbSporeIntervalTicks)
                SpawnGiantFungiBulbSpore(target);
        }
    }

    private void SpawnGiantFungiBulbSpore(Player target)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        var tree = GetTree();
        if (spawner == null || tree == null)
        {
            _junglePlantShotCounter = GiantFungiBulbRetryTicks;
            return;
        }
        Vector3 origin = GlobalPosition + Vector3.Up * 0.6f;
        var existing = new System.Collections.Generic.HashSet<Enemy>();
        foreach (Node node in tree.GetNodesInGroup("enemy"))
            if (node is Enemy existingEnemy && existingEnemy.TypeId == "FungiSpore")
                existing.Add(existingEnemy);
        spawner.SpawnMinion("FungiSpore", origin);
        Enemy? spore = null;
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node is Enemy enemy && enemy.TypeId == "FungiSpore" && !existing.Contains(enemy))
            {
                spore = enemy;
                break;
            }
        }
        if (spore == null)
        {
            _junglePlantShotCounter = GiantFungiBulbRetryTicks;
            return;
        }
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 delta = targetCenter - origin;
        delta.X += GD.RandRange(-10, 10) * JunglePlantPixel;
        delta.Y += GD.RandRange(-10, 10) * JunglePlantPixel;
        Vector3 direction = delta.LengthSquared() > 0.000001f ? delta.Normalized() : Vector3.Forward;
        spore.SetFungalSporeVelocityPxPerTick(direction * GiantFungiBulbSporeSpeedPxPerTick);
        JunglePlantSporesSpawned++;
        _junglePlantShotCounter = 0f;
    }

    private void FireClingerVileSpit(Player target)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null)
        {
            // Vanilla failed line-of-sight/clear-space path sets localAI[0] = 100.
            _junglePlantShotCounter = ClingerRetryTicks;
            return;
        }
        Vector3 origin = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 toTarget = target.GlobalPosition + Vector3.Up * 0.8f - origin;
        Vector3 direction = toTarget.LengthSquared() > 0.000001f ? toTarget.Normalized() : Vector3.Forward;
        spawner.SpawnHostileProjectile(
            origin,
            direction * (ClingerProjectileSpeedPxPerTick * JunglePlantPixel * 60f),
            new Color(0.67f, 0.8f, 0.36f),
            ClingerProjectileDamage,
            0.25f,
            5f,
            target,
            "Projectile_96",
            1,
            0.0406f,
            10f,
            false,
            TypeId,
            this);
        JunglePlantShotsFired++;
        _junglePlantShotCounter = 0f;
    }

    public void ResetJunglePlantForTest()
    {
        _junglePlantState = default;
        _junglePlantTickAccumulator = 0f;
        _junglePlantShotCounter = 0f;
    }

    public void SetJunglePlantShotCounterForTest(float ticks) => _junglePlantShotCounter = ticks;

    public void SetJunglePlantPhaseForTest(float phase)
    {
        _junglePlantState.Phase = phase;
        _junglePlantTickAccumulator = 0f;
    }

    public void AdvanceJunglePlantForTest(int ticks)
    {
        if (!_junglePlantActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepJunglePlantTick(target);
        }
    }
}
