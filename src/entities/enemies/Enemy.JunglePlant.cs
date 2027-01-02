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
    public const float JunglePlantDefaultBodySizePx = 30f;
    public const float GiantFungiBulbBodySizePx = 36f;
    public const float JunglePlantFiringHalfWidthPx = 910f;
    public const float JunglePlantFiringHalfHeightPx = 550f;
    public const float JunglePlantJitterMaxPx = 10f;
    public const float GiantFungiBulbAimCompensationScale = 0.1f;

    public enum JunglePlantAnchorStatus
    {
        Active,
        OutOfWorld,
        Lost,
    }

    public struct JunglePlantShotStep
    {
        public float Counter;
        public bool FireTriggered;
    }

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
    private Vector3I _junglePlantAnchorCell;
    private bool _junglePlantHasAnchorCell;
    private Vector2? _junglePlantJitterOverride;

    public bool IsJunglePlant => _junglePlantActive;
    public bool JunglePlantHasAnchorCell => _junglePlantHasAnchorCell;
    public Vector3I JunglePlantAnchorCell => _junglePlantAnchorCell;
    public int JunglePlantAnchorDespawns { get; private set; }
    public Vector3 JunglePlantLastShotVelocityPxPerTick { get; private set; }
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
        JunglePlantAnchorDespawns = 0;
        JunglePlantLastShotVelocityPxPerTick = Vector3.Zero;
        _junglePlantAnchorCell = default;
        _junglePlantHasAnchorCell = false;
        _junglePlantJitterOverride = null;
        TryResolveJunglePlantAnchorCell();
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

    /// <summary>Vanilla anchor check: InWorld margin 5 then active tile (NPC.cs 19261-19272).</summary>
    public static JunglePlantAnchorStatus EvaluateJunglePlantAnchor(bool inWorld,
        bool anchorTileActive) =>
        !inWorld
            ? JunglePlantAnchorStatus.OutOfWorld
            : anchorTileActive
                ? JunglePlantAnchorStatus.Active
                : JunglePlantAnchorStatus.Lost;

    /// <summary>
    /// Vanilla localAI[0] firing counter for Clinger (120/100 retry) and Giant
    /// Fungi Bulb (150/130 retry): optional justHit zeroes first, then +=1; at
    /// interval either fires and resets 0 when allowed or sets retry counter.
    /// </summary>
    public static JunglePlantShotStep StepJunglePlantShot(float counter,
        float intervalTicks, bool canFire, float retryTicks, bool justHit = false)
    {
        if (justHit) counter = 0f;
        counter += 1f;
        bool fire = false;
        if (counter >= intervalTicks)
        {
            if (canFire)
            {
                counter = 0f;
                fire = true;
            }
            else
            {
                counter = retryTicks;
            }
        }
        return new JunglePlantShotStep { Counter = counter, FireTriggered = fire };
    }

    /// <summary>Vanilla AI_GlobalFiringDistanceCheck (NPC.cs 47267-47273) using
    /// the 1920x1200 max view size inflated by -50: ±910 x ±550 around target.</summary>
    public static bool JunglePlantInFiringDistancePx(float shootXPx, float shootYPx,
        float targetXPx, float targetYPx)
    {
        int sx = (int)shootXPx;
        int sy = (int)shootYPx;
        int tx = (int)targetXPx;
        int ty = (int)targetYPx;
        return sx >= tx - (int)JunglePlantFiringHalfWidthPx &&
            sx < tx + (int)JunglePlantFiringHalfWidthPx &&
            sy >= ty - (int)JunglePlantFiringHalfHeightPx &&
            sy < ty + (int)JunglePlantFiringHalfHeightPx;
    }

    /// <summary>Map 2D screen aim (X right, Y down) + screen jitter onto the 3D
    /// Godot-up vector: X + jx, Y - jy, Z unchanged.</summary>
    public static Vector3 ComputeJunglePlantJitteredAimPx(Vector3 toTargetPx,
        Vector2 screenJitterPx) => new(
            toTargetPx.X + screenJitterPx.X,
            toTargetPx.Y - screenJitterPx.Y,
            toTargetPx.Z);

    public static Vector3 ComputeJunglePlantVelocityPx(Vector3 aimPx,
        float speedPxPerTick)
    {
        float length = aimPx.Length();
        if (length <= 0.000001f || speedPxPerTick <= 0f)
            return Vector3.Forward * speedPxPerTick;
        return aimPx / length * speedPxPerTick;
    }

    /// <summary>
    /// Vanilla Giant Fungi Bulb spore aim (NPC.cs 19434-19444): horizontal aim
    /// includes ±10 jitter; num228 = |aimX*0.1| unless target top-left is below
    /// the anchor center on screen, in which case it is 0; screen Y adds ±10
    /// jitter minus num228. Converted from screen-down to Godot-up Y.
    /// </summary>
    public static Vector3 ComputeGiantFungiBulbAimPx(Vector3 toTargetFromHeadPx,
        float anchorToTargetTopLeftScreenYPx, Vector2 screenJitterPx)
    {
        float aimX = toTargetFromHeadPx.X + screenJitterPx.X;
        float compensation = anchorToTargetTopLeftScreenYPx > 0f
            ? 0f
            : Mathf.Abs(aimX * GiantFungiBulbAimCompensationScale);
        float targetScreenY = -toTargetFromHeadPx.Y;
        float aimScreenY = targetScreenY + screenJitterPx.Y - compensation;
        return new Vector3(aimX, -aimScreenY, toTargetFromHeadPx.Z);
    }

    private Vector2 NextJunglePlantScreenJitterPx()
    {
        if (_junglePlantJitterOverride.HasValue)
            return _junglePlantJitterOverride.Value;
        return new Vector2(
            GD.RandRange(-10, 10),
            GD.RandRange(-10, 10));
    }

    private float JunglePlantBodySizePx() => _junglePlantTypeId == "GiantFungiBulb"
        ? GiantFungiBulbBodySizePx
        : JunglePlantDefaultBodySizePx;

    private bool TryResolveJunglePlantAnchorCell()
    {
        var terrain = Player?.MainScene?.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 center = _junglePlantAnchor + Vector3.Up * 0.6f;
        Vector3I centerCell = FluidSystem.WorldToCell(center);
        bool found = false;
        float bestDistance = float.MaxValue;
        Vector3I best = default;
        for (int dx = -4; dx <= 4; dx++)
        {
            for (int dy = -4; dy <= 4; dy++)
            {
                for (int dz = -4; dz <= 4; dz++)
                {
                    Vector3I cell = centerCell + new Vector3I(dx, dy, dz);
                    if ((int)tool.GetVoxel(cell) == 0) continue;
                    float distance = dx * dx + dy * dy + dz * dz;
                    if (distance >= bestDistance) continue;
                    bestDistance = distance;
                    best = cell;
                    found = true;
                }
            }
        }
        if (!found) return false;
        _junglePlantAnchorCell = best;
        _junglePlantHasAnchorCell = true;
        return true;
    }

    private bool CheckJunglePlantAnchorAlive()
    {
        if (!_junglePlantHasAnchorCell) return true;
        Vector3I cell = _junglePlantAnchorCell;
        bool inWorld = cell.X >= WorldPlan.MinWorldX + 5 &&
            cell.X <= WorldPlan.MaxWorldX - 5 &&
            cell.Z >= WorldPlan.MinWorldZ + 5 &&
            cell.Z <= WorldPlan.MaxWorldZ - 5 &&
            cell.Y >= WorldPlan.MinWorldY + 5 &&
            cell.Y <= WorldPlan.SkyCeilingY - 5;
        bool active = false;
        var terrain = Player?.MainScene?.Terrain;
        if (terrain != null)
        {
            using var tool = terrain.GetVoxelTool();
            active = tool != null && (int)tool.GetVoxel(cell) != 0;
        }
        switch (EvaluateJunglePlantAnchor(inWorld, active))
        {
            case JunglePlantAnchorStatus.Active:
                return true;
            case JunglePlantAnchorStatus.OutOfWorld:
                return false;
            default:
                DespawnJunglePlantFromLostAnchor();
                return false;
        }
    }

    private void DespawnJunglePlantFromLostAnchor()
    {
        // Vanilla life=-1; HitEffect(); active=false without normal loot/credit.
        _junglePlantActive = false;
        _junglePlantHasAnchorCell = false;
        JunglePlantAnchorDespawns++;
        Velocity = Vector3.Zero;
        if (IsInsideTree())
            QueueFree();
    }

    private bool JunglePlantBodyOverlapsSolid()
    {
        var terrain = Player?.MainScene?.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 center = GlobalPosition + Vector3.Up * 0.6f;
        float half = JunglePlantBodySizePx() * JunglePlantPixel * 0.5f;
        Vector3I min = FluidSystem.WorldToCell(center - new Vector3(half, half, half));
        Vector3I max = FluidSystem.WorldToCell(center + new Vector3(half - 0.001f, half - 0.001f, half - 0.001f));
        for (int x = min.X; x <= max.X; x++)
        {
            for (int y = min.Y; y <= max.Y; y++)
            {
                for (int z = min.Z; z <= max.Z; z++)
                {
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, z))))
                        return true;
                }
            }
        }
        return false;
    }

    private bool JunglePlantCanHitTarget(Player target)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 from = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 to = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private bool JunglePlantFiringDistanceCheck(Player target)
    {
        Vector3 shoot = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        float shootXPx = shoot.X / JunglePlantPixel;
        float shootYPx = -shoot.Y / JunglePlantPixel;
        float targetXPx = targetCenter.X / JunglePlantPixel;
        float targetYPx = -targetCenter.Y / JunglePlantPixel;
        return JunglePlantInFiringDistancePx(shootXPx, shootYPx, targetXPx, targetYPx);
    }

    private bool CanClingerFire(Player target)
    {
        if (Player?.MainScene?.SpawnManager == null) return false;
        return !JunglePlantBodyOverlapsSolid() &&
            JunglePlantFiringDistanceCheck(target) &&
            JunglePlantCanHitTarget(target);
    }

    private bool CanGiantFungiBulbFire(Player target)
    {
        if (Player?.MainScene?.SpawnManager == null) return false;
        return !JunglePlantBodyOverlapsSolid() &&
            JunglePlantFiringDistanceCheck(target) &&
            JunglePlantCanHitTarget(target);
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
        _junglePlantTickAccumulator += dt * 60f;
        int steps = (int)_junglePlantTickAccumulator;
        if (steps <= 0) return;
        _junglePlantTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (!_junglePlantActive || IsDead) return;
            Player? target = Player;
            bool targetValid = target != null &&
                GodotObject.IsInstanceValid(target) && !target.IsDead;
            StepJunglePlantTick(targetValid ? target : null);
        }
    }

    private void StepJunglePlantTick(Player? target)
    {
        if (!_junglePlantActive) return;
        if (!CheckJunglePlantAnchorAlive()) return;
        if (target == null || !GodotObject.IsInstanceValid(target) ||
            target.IsDead) return;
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
            bool canFire = CanClingerFire(target);
            var shot = StepJunglePlantShot(_junglePlantShotCounter,
                ClingerShotIntervalTicks, canFire, ClingerRetryTicks);
            _junglePlantShotCounter = shot.Counter;
            if (shot.FireTriggered && !FireClingerVileSpit(target))
                _junglePlantShotCounter = ClingerRetryTicks;
        }
        else if (_junglePlantTypeId == "GiantFungiBulb")
        {
            bool canFire = CanGiantFungiBulbFire(target);
            var shot = StepJunglePlantShot(_junglePlantShotCounter,
                GiantFungiBulbSporeIntervalTicks, canFire, GiantFungiBulbRetryTicks);
            _junglePlantShotCounter = shot.Counter;
            if (shot.FireTriggered && !SpawnGiantFungiBulbSpore(target))
                _junglePlantShotCounter = GiantFungiBulbRetryTicks;
        }
    }

    private bool SpawnGiantFungiBulbSpore(Player target)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        var tree = GetTree();
        if (spawner == null || tree == null)
            return false;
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
            return false;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - origin) / JunglePlantPixel;
        Vector2 jitter = NextJunglePlantScreenJitterPx();
        Vector3 anchorCenter = _junglePlantAnchor + Vector3.Up * 0.6f;
        // Vanilla num222 for the compensation is still the anchor-target TOP
        // offset (player.Center.Y - height/2 - anchorCenter.Y) in screen Y.
        float anchorToTargetTopLeftScreenYPx =
            (anchorCenter.Y - targetCenter.Y) / JunglePlantPixel -
            JunglePlantBodySizePx() * 0.5f;
        Vector3 aimPx = ComputeGiantFungiBulbAimPx(toTargetPx,
            anchorToTargetTopLeftScreenYPx, jitter);
        Vector3 velocityPx = ComputeJunglePlantVelocityPx(aimPx,
            GiantFungiBulbSporeSpeedPxPerTick);
        spore.SetFungalSporeVelocityPxPerTick(velocityPx);
        JunglePlantLastShotVelocityPxPerTick = velocityPx;
        JunglePlantSporesSpawned++;
        _junglePlantShotCounter = 0f;
        return true;
    }

    private bool FireClingerVileSpit(Player target)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null)
            return false;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 toTargetPx = (target.GlobalPosition + Vector3.Up * 0.8f - origin) /
            JunglePlantPixel;
        Vector2 jitter = NextJunglePlantScreenJitterPx();
        Vector3 aimPx = ComputeJunglePlantJitteredAimPx(toTargetPx, jitter);
        Vector3 velocityPx = ComputeJunglePlantVelocityPx(aimPx,
            ClingerProjectileSpeedPxPerTick);
        spawner.SpawnHostileProjectile(
            origin,
            velocityPx * (JunglePlantPixel * 60f),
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
        JunglePlantLastShotVelocityPxPerTick = velocityPx;
        JunglePlantShotsFired++;
        _junglePlantShotCounter = 0f;
        return true;
    }

    public void ResetJunglePlantForTest()
    {
        _junglePlantState = default;
        _junglePlantTickAccumulator = 0f;
        _junglePlantShotCounter = 0f;
        JunglePlantLastShotVelocityPxPerTick = Vector3.Zero;
    }

    public void SetJunglePlantAnchorCellForTest(Vector3I cell)
    {
        _junglePlantAnchorCell = cell;
        _junglePlantHasAnchorCell = true;
    }

    public void SetJunglePlantAimJitterForTest(float x, float y) =>
        _junglePlantJitterOverride = new Vector2(x, y);

    public void ClearJunglePlantAimJitterForTest() =>
        _junglePlantJitterOverride = null;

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
        bool targetValid = target != null &&
            GodotObject.IsInstanceValid(target) && !target.IsDead;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (!_junglePlantActive || IsDead) return;
            StepJunglePlantTick(targetValid ? target : null);
        }
    }
}
