using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_003 Solar Drakomire 415 runtime (SetDefaults
/// 12913-12925: 800 HP / 32 DEF / 55 DMG / knockBackResist .2, 60x40,
/// aiStyle 3; pre-AI 48091-48147; flag8=false 48338; movement 4/.1/.95
/// 49145-49188; rider hide 49313-49320; step-up column 50551;
/// NotDiscouraged case 415 50832; busy action 50854; death shield 629
/// 66106). The pre-AI owns the ai[2] charge/cooldown cycle that spawns
/// Solar Flare 516 at ai2 == -18 / -26 / -34 and hides 415 while an active
/// Drakomire Rider 416 stores its runtime id in ai[0].
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi003DrakomireNpcId = 415;
    public const int LunarAi075RiderNpcId = 416;
    public const int LunarAi009SolarFlareNpcId = 516;
    public const float LunarAi003DrakomireBaseKnockbackResist = 0.2f;
    public const float LunarAi003DrakomireChargeMax = 42f;
    public const int LunarAi003DrakomireHitCooldownTicks = 120;
    public const int LunarAi003DrakomireFlareCountCap = 6;
    public const int LunarAi003DrakomireFlareCapCooldownTicks = 90;
    public const int LunarAi003DrakomireMinimumCooldownTicks = 180;
    public const int LunarAi003DrakomireCooldownStepTicks = 30;
    public const int LunarAi003DrakomireCooldownRollCount = 10;
    public const int LunarAi003DrakomireFirstFlareTick = 18;
    public const int LunarAi003DrakomireSecondFlareTick = 26;
    public const int LunarAi003DrakomireThirdFlareTick = 34;
    public const float LunarAi003DrakomireChargeDecay = 0.8f;
    public const float LunarAi003DrakomireSpawnForwardPx = 45f;
    public const float LunarAi003DrakomireSpawnDownPx = 8f;
    public const float LunarAi003DrakomireDustForwardPx = 40f;
    public const int LunarAi003DrakomireDustCount = 20;
    public const int LunarAi003DrakomireDustType = 259;
    public const float LunarAi003DrakomireDustScaleBase = 0.3f;
    public const float LunarAi003DrakomireDustFadeIn = 0.7f;

    public static float ResolveLunarAi003DrakomireKnockbackResist(
        string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return LunarAi003DrakomireBaseKnockbackResist * difficultyMult;
    }

    public struct LunarAi003DrakomirePreContext
    {
        public bool TargetAvailable;
        public Vector3 ToTargetCenterPx;
        public bool TargetCenterLineOfSight;
        public int ActiveSolarFlareCount;
        public bool JustHit;
        public bool OnFloor;
        public int CooldownRoll10;
        public bool OverrideFacingSign;
        public int FacingSign;
    }

    public struct LunarAi003DrakomirePreResult
    {
        public Enemy.Ai003FighterState State;
        public bool ShortCircuit;
        public bool ChargeTriggered;
        public bool SpawnFlareTriggered;
        public Vector3 SpawnFlareOffsetPx;
        public Vector3 DustOffsetPx;
        public bool FlareCapReached;
        public bool CooldownRolled;
        public bool CooldownReset;
        public float CooldownResetValue;
    }

    private static Vector3 DrakomireHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private static Vector3 DrakomireNormalize(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    private static int DrakomireFacingSign(in Enemy.Ai003FighterState state,
        bool overrideEnabled, int overrideSign)
    {
        if (overrideEnabled && overrideSign != 0)
            return overrideSign < 0 ? -1 : 1;
        if (state.FacingSign != 0)
            return state.FacingSign < 0 ? -1 : 1;
        if (state.Heading.X < -0.0001f) return -1;
        return 1;
    }

    private static Vector3 DrakomireForward(in Enemy.Ai003FighterState state,
        int facingSign)
    {
        Vector3 heading = DrakomireNormalize(state.Heading);
        if (heading.LengthSquared() > 0.000001f) return heading;
        return facingSign < 0 ? Vector3.Left : Vector3.Right;
    }

    private static Enemy.Ai003FighterState ApplyDrakomireEarlyGravity(
        Enemy.Ai003FighterState state, bool onFloor)
    {
        if (onFloor && state.VelocityPx.Y <= 0f)
        {
            state.VelocityPx.Y = 0f;
        }
        else
        {
            state.VelocityPx.Y -= Enemy.Ai003FighterGravityPx;
            if (state.VelocityPx.Y < -Enemy.Ai003FighterMaxFallPx)
                state.VelocityPx.Y = -Enemy.Ai003FighterMaxFallPx;
        }
        return state;
    }

    /// <summary>
    /// Pure vanilla 415 pre-AI block (NPC.cs 48091-48147). Mirrors the
    /// ai[2] timer order exactly: justHit sets 120, positive values decay
    /// first, ai2==0 checks the &gt;6 active 516 cap and the same-side +
    /// center line-of-sight charge trigger, and the negative branch decrements
    /// before testing -18/-26/-34 and the -42 cooldown roll. Early return
    /// short-circuits AI_003 while post-AI gravity still applies.
    /// </summary>
    public static LunarAi003DrakomirePreResult StepLunarAi003DrakomirePreAi(
        Enemy.Ai003FighterState state,
        in LunarAi003DrakomirePreContext ctx)
    {
        Enemy.Ai003FighterState s = state;
        var result = new LunarAi003DrakomirePreResult
        {
            State = state,
        };
        int facing = DrakomireFacingSign(s, ctx.OverrideFacingSign, ctx.FacingSign);

        if (ctx.JustHit)
            s.Ai2 = LunarAi003DrakomireHitCooldownTicks;

        if (s.Ai2 > 0f)
            s.Ai2 -= 1f;

        if (s.Ai2 == 0f)
        {
            if (ctx.ActiveSolarFlareCount > LunarAi003DrakomireFlareCountCap)
            {
                s.Ai2 = LunarAi003DrakomireFlareCapCooldownTicks;
                result.FlareCapReached = true;
            }
            else if (ctx.TargetAvailable)
            {
                float dx = ctx.ToTargetCenterPx.X;
                bool sameSide = (dx < 0f && facing < 0) ||
                    (dx > 0f && facing > 0);
                if (sameSide && ctx.TargetCenterLineOfSight)
                {
                    s.Ai2 = -1f;
                    result.ChargeTriggered = true;
                }
            }
        }
        else if (s.Ai2 < 0f &&
            s.Ai2 > -LunarAi003DrakomireChargeMax)
        {
            s.Ai2 -= 1f;
            if (s.Ai2 == -LunarAi003DrakomireChargeMax)
            {
                int roll = Mathf.Clamp(ctx.CooldownRoll10, 0,
                    LunarAi003DrakomireCooldownRollCount - 1);
                s.Ai2 = LunarAi003DrakomireMinimumCooldownTicks +
                    LunarAi003DrakomireCooldownStepTicks * roll;
                result.CooldownRolled = true;
                result.CooldownReset = true;
                result.CooldownResetValue = s.Ai2;
            }

            s.VelocityPx.X *= LunarAi003DrakomireChargeDecay;
            s.VelocityPx.Z *= LunarAi003DrakomireChargeDecay;

            bool spawnTick =
                s.Ai2 == -LunarAi003DrakomireFirstFlareTick ||
                s.Ai2 == -LunarAi003DrakomireSecondFlareTick ||
                s.Ai2 == -LunarAi003DrakomireThirdFlareTick;
            if (spawnTick)
            {
                if (s.VelocityPx.X > -0.5f && s.VelocityPx.X < 0.5f)
                    s.VelocityPx.X = 0f;
                Vector3 forward = DrakomireForward(s, facing);
                result.DustOffsetPx = forward *
                    LunarAi003DrakomireDustForwardPx;
                // Terraria Center.Y + 8 (screen down) maps to Godot -Y.
                result.SpawnFlareOffsetPx = forward *
                    LunarAi003DrakomireSpawnForwardPx +
                    Vector3.Down * LunarAi003DrakomireSpawnDownPx;
                result.SpawnFlareTriggered = true;
            }

            result.ShortCircuit = true;
            s = ApplyDrakomireEarlyGravity(s, ctx.OnFloor);
            result.State = s;
            return result;
        }

        result.State = s;
        return result;
    }

    /// <summary>
    /// Vanilla 415 hide rule (NPC.cs 49313-49320): hidden while any active
    /// 416 Drakomire Rider has ai[0] == this NPC's whoAmI. Pure helper for
    /// tests over the rider (type, ai0) snapshot.
    /// </summary>
    public static bool ShouldLunarAi003DrakomireHide(int whoAmI,
        System.Collections.Generic.IEnumerable<(int NpcType, float Ai0)> npcs)
    {
        foreach (var npc in npcs)
        {
            if (npc.NpcType == LunarAi075RiderNpcId &&
                Mathf.Abs(npc.Ai0 - whoAmI) < 0.001f)
                return true;
        }
        return false;
    }

    private bool _lunarAi003DrakomireActive;
    private Enemy.Ai003FighterProfile _lunarAi003DrakomireProfile;
    private Enemy.Ai003FighterState _lunarAi003DrakomireState;
    private float _lunarAi003DrakomireAccumulator;
    private bool _lunarAi003DrakomireJustHit;
    private bool _lunarAi003DrakomireHasLastPos;
    private Vector3 _lunarAi003DrakomireLastPos;
    private bool _lunarAi003DrakomireGrounded;
    private int _lunarAi003DrakomireStepUps;
    private int _lunarAi003DrakomireChargeTriggers;
    private int _lunarAi003DrakomireFlaresSpawned;
    private int _lunarAi003DrakomireFlareCapHits;
    private int _lunarAi003DrakomireCooldownRolls;
    private bool _lunarAi003DrakomireHidden;
    private int _lunarAi003DrakomireCooldownRollOverrideForTest = -1;
    private Vector3 _lunarAi003DrakomireLastFlareOffsetPx;
    private Vector3 _lunarAi003DrakomireLastDustOffsetPx;

    public int LunarNpcRuntimeId { get; private set; }
    private static int _nextLunarNpcRuntimeId;
    private int EnsureLunarNpcRuntimeId()
    {
        if (LunarNpcRuntimeId == 0)
            LunarNpcRuntimeId = ++_nextLunarNpcRuntimeId;
        return LunarNpcRuntimeId;
    }

    public bool IsLunarAi003Drakomire => _lunarAi003DrakomireActive;
    public float LunarAi003DrakomireAi0 => _lunarAi003DrakomireState.Ai0;
    public float LunarAi003DrakomireAi1 => _lunarAi003DrakomireState.Ai1;
    public float LunarAi003DrakomireAi2 => _lunarAi003DrakomireState.Ai2;
    public float LunarAi003DrakomireAi3 => _lunarAi003DrakomireState.Ai3;
    public Vector3 LunarAi003DrakomireVelocityPx =>
        _lunarAi003DrakomireState.VelocityPx;
    public Vector3 LunarAi003DrakomireHeading =>
        _lunarAi003DrakomireState.Heading;
    public int LunarAi003DrakomireFacingSign =>
        _lunarAi003DrakomireState.FacingSign;
    public float LunarAi003DrakomireMaxSpeedPx =>
        _lunarAi003DrakomireProfile.BaseMaxSpeedPx;
    public bool LunarAi003DrakomireDoorPushAllowed =>
        _lunarAi003DrakomireProfile.DoorPushAllowed;
    public bool LunarAi003DrakomireGrounded =>
        _lunarAi003DrakomireGrounded;
    public bool LunarAi003DrakomireDespawnEncouraged =>
        _lunarAi003DrakomireState.DespawnEncouraged;
    public bool LunarAi003DrakomireHidden =>
        _lunarAi003DrakomireHidden;
    public int LunarAi003DrakomireStepUps =>
        _lunarAi003DrakomireStepUps;
    public int LunarAi003DrakomireChargeTriggers =>
        _lunarAi003DrakomireChargeTriggers;
    public int LunarAi003DrakomireFlaresSpawned =>
        _lunarAi003DrakomireFlaresSpawned;
    public int LunarAi003DrakomireFlareCapHits =>
        _lunarAi003DrakomireFlareCapHits;
    public int LunarAi003DrakomireCooldownRolls =>
        _lunarAi003DrakomireCooldownRolls;
    public Vector3 LunarAi003DrakomireLastFlareOffsetPx =>
        _lunarAi003DrakomireLastFlareOffsetPx;
    public Vector3 LunarAi003DrakomireLastDustOffsetPx =>
        _lunarAi003DrakomireLastDustOffsetPx;

    private void ConfigureLunarAi003Drakomire()
    {
        _lunarAi003DrakomireActive = TypeId is
            "SolarDrakomire" or "Drakomire" or "LunarEnemy_415";
        if (!_lunarAi003DrakomireActive) return;
        _lunarAi003DrakomireProfile =
            Enemy.ResolveAi003FighterProfile("SolarDrakomire");
        if (!_lunarAi003DrakomireProfile.Valid)
        {
            _lunarAi003DrakomireActive = false;
            return;
        }
        EnsureLunarNpcRuntimeId();
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003DrakomireKnockback(main);
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003DrakomirePlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003DrakomireState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003DrakomireAccumulator = 0f;
        _lunarAi003DrakomireJustHit = false;
        _lunarAi003DrakomireHasLastPos = false;
        _lunarAi003DrakomireLastPos = GlobalPosition;
        _lunarAi003DrakomireGrounded = true;
        _lunarAi003DrakomireStepUps = 0;
        _lunarAi003DrakomireChargeTriggers = 0;
        _lunarAi003DrakomireFlaresSpawned = 0;
        _lunarAi003DrakomireFlareCapHits = 0;
        _lunarAi003DrakomireCooldownRolls = 0;
        _lunarAi003DrakomireHidden = false;
        _lunarAi003DrakomireLastFlareOffsetPx = Vector3.Zero;
        _lunarAi003DrakomireLastDustOffsetPx = Vector3.Zero;
        ApplyLunarAi003DrakomireVisibility(false);
    }

    private void SyncLunarAi003DrakomireKnockback(Main? main)
    {
        if (Health == null) return;
        // Repository Health.KnockbackResistance is inverted: 1 - vanilla
        // knockBackResist.
        float resist = ResolveLunarAi003DrakomireKnockbackResist(
            main?.WorldDifficulty);
        Health.KnockbackResistance = 1f - resist;
    }

    private Player? ResolveLunarAi003DrakomirePlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0 ? players[0] as Player : null;
    }

    private float LunarAi003DrakomireHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 1.15f;
    }

    private float LunarAi003DrakomireRadius()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return Mathf.Max(box.Size.X, box.Size.Z) * 0.5f *
                Mathf.Max(Mathf.Abs(HitCollider.Scale.X),
                    Mathf.Abs(HitCollider.Scale.Z));
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Radius * Mathf.Max(Mathf.Abs(HitCollider.Scale.X),
                Mathf.Abs(HitCollider.Scale.Z));
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius *
                Mathf.Max(Mathf.Abs(HitCollider.Scale.X),
                    Mathf.Abs(HitCollider.Scale.Z));
        return 1.0f;
    }

    private bool ProbeLunarAi003DrakomireGrounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi003DrakomireHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 &&
            hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi003DrakomireTopAboveWorldSurface()
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 localTop = terrain.ToLocal(
            GlobalPosition + Vector3.Up *
                LunarAi003DrakomireHalfHeight());
        int voxelX = Mathf.FloorToInt(localTop.X);
        int voxelY = Mathf.FloorToInt(localTop.Y);
        int voxelZ = Mathf.FloorToInt(localTop.Z);
        int surfaceHeight = BiomeDetector.GetSurfaceHeight(voxelX, voxelZ);
        return voxelY > surfaceHeight;
    }

    private bool LunarAi003DrakomireWorldCanHit(Player target)
    {
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return true;
        Vector3 delta = target.GlobalPosition - GlobalPosition;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(GlobalPosition, delta / dist, castDist);
        return hit == null;
    }

    private void ProbeLunarAi003DrakomireAhead(Vector3 heading,
        float radius, out bool footSolid, out bool torsoBlocked,
        out bool headBlocked, out bool aboveHeadBlocked,
        out bool stepPossible, out bool ledgeNoFloor)
    {
        footSolid = false;
        torsoBlocked = false;
        headBlocked = false;
        aboveHeadBlocked = false;
        stepPossible = false;
        ledgeNoFloor = false;
        var terrain = (GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null || heading.LengthSquared() < 0.000001f) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;

        float halfHeight = LunarAi003DrakomireHalfHeight();
        Vector3 feet = GlobalPosition - Vector3.Up * halfHeight;
        // NPC.cs 50551: 415 uses the widened forward probe
        // (width/2 + 16) * direction instead of width/2 + 15.
        Vector3 probe = feet + heading * (radius + Constants.BlockSize * 0.99f) +
            Vector3.Up * 0.05f;
        Vector3I feetCell = FluidSystem.WorldToCell(probe);
        bool Solid(Vector3I cell) =>
            Blocks.IsSolidModel((int)tool.GetVoxel(cell));

        footSolid = Solid(feetCell);
        torsoBlocked = Solid(feetCell + Vector3I.Up);
        headBlocked = Solid(feetCell + Vector3I.Up * 2);
        aboveHeadBlocked = Solid(feetCell + Vector3I.Up * 3);
        stepPossible = footSolid && !torsoBlocked && !headBlocked &&
            !aboveHeadBlocked && !Solid(feetCell + Vector3I.Up * 4);

        bool floorAhead = Solid(feetCell + Vector3I.Down);
        Vector3I nextCell = FluidSystem.WorldToCell(
            probe + heading * (Constants.BlockSize * 0.99f));
        bool floorNext = Solid(nextCell + Vector3I.Down);
        bool verticallyClear = !footSolid && !torsoBlocked && !headBlocked &&
            !aboveHeadBlocked;
        ledgeNoFloor = verticallyClear && !floorAhead && !floorNext;
    }

    private int CountActiveLunarAi009SolarFlares()
    {
        int count = 0;
        var nodes = GetTree()?.GetNodesInGroup("lunar_enemy");
        if (nodes == null) return 0;
        foreach (Node node in nodes)
        {
            if (node is LunarEnemy enemy && GodotObject.IsInstanceValid(enemy) &&
                !enemy.IsQueuedForDeletion() && !enemy.IsDead &&
                enemy.TypeId == "SolarFlare")
                count++;
        }
        return count;
    }

    private bool HasActiveLunarAi075RiderFor(int whoAmI)
    {
        var nodes = GetTree()?.GetNodesInGroup("lunar_enemy");
        if (nodes == null) return false;
        foreach (Node node in nodes)
        {
            if (node is LunarEnemy rider && GodotObject.IsInstanceValid(rider) &&
                !rider.IsQueuedForDeletion() && !rider.IsDead &&
                rider.TypeId == "SolarDrakomireRider" &&
                rider.IsLunarAi075DrakomireRider &&
                Mathf.Abs(rider.LunarAi075MountId - whoAmI) < 0.001f)
                return true;
        }
        return false;
    }

    private void ApplyLunarAi003DrakomireVisibility(bool hidden)
    {
        var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        if (sprite != null) sprite.Visible = !hidden;
        if (GetNodeOrNull<Node3D>("Enemy3dModel") is { } model)
            model.Visible = !hidden;
    }

    private void UpdateLunarAi003DrakomireHidden()
    {
        bool hidden = HasActiveLunarAi075RiderFor(EnsureLunarNpcRuntimeId());
        if (hidden == _lunarAi003DrakomireHidden) return;
        _lunarAi003DrakomireHidden = hidden;
        ApplyLunarAi003DrakomireVisibility(hidden);
    }

    private bool TryTickLunarAi003Drakomire(float dt)
    {
        if (!_lunarAi003DrakomireActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi003DrakomirePlayer();
        if (target == null) return true;
        _lunarAi003DrakomireAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi003DrakomireAccumulator);
        if (steps <= 0) return true;
        _lunarAi003DrakomireAccumulator -= steps;
        bool justHit = _lunarAi003DrakomireJustHit;
        _lunarAi003DrakomireJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi003DrakomireTick(target, justHit && i == 0);
        }
        return true;
    }

    private void StepLunarAi003DrakomireTick(Player target, bool justHit)
    {
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi003DrakomireKnockback(main);
        bool targetAvailable = GodotObject.IsInstanceValid(target);
        bool targetValid = targetAvailable && !target.IsDead;
        bool onFloor = ProbeLunarAi003DrakomireGrounded();
        float halfHeight = LunarAi003DrakomireHalfHeight();
        float radius = LunarAi003DrakomireRadius();
        float selfBottom = GlobalPosition.Y - halfHeight;
        float selfTop = GlobalPosition.Y + halfHeight;

        Vector3 targetHeading = Vector3.Zero;
        bool targetAtOrAboveBottom = false;
        bool playerOverlap = false;
        float horizontalDistancePx = 900f;
        float verticalDeltaPx = 0f;
        float targetCenterDistancePx = 900f;
        float playerBottom = GlobalPosition.Y;
        Vector3 toTargetCenterPx = Vector3.Zero;
        bool centerLineOfSight = false;
        if (targetAvailable)
        {
            targetHeading = DrakomireNormalize(
                target.GlobalPosition - GlobalPosition);
            playerBottom = target.GlobalPosition.Y - target.FeetOffsetY;
            Vector3 delta = target.GlobalPosition - GlobalPosition;
            float horizontal = new Vector2(delta.X, delta.Z).Length();
            horizontalDistancePx = horizontal / Enemy.Ai003FighterPixel;
            verticalDeltaPx = delta.Y / Enemy.Ai003FighterPixel;
            targetCenterDistancePx = delta.Length() / Enemy.Ai003FighterPixel;
            playerOverlap = horizontal < 0.85f && Mathf.Abs(delta.Y) < 1.5f;
            targetAtOrAboveBottom = playerBottom >= selfBottom - 0.01f;
            toTargetCenterPx = delta / Enemy.Ai003FighterPixel;
            centerLineOfSight = LunarAi003DrakomireWorldCanHit(target);
        }

        bool moved = _lunarAi003DrakomireHasLastPos &&
            DrakomireHorizontal(GlobalPosition - _lunarAi003DrakomireLastPos)
                .LengthSquared() > 0.00000001f;
        _lunarAi003DrakomireLastPos = GlobalPosition;
        _lunarAi003DrakomireHasLastPos = true;

        int roll = _lunarAi003DrakomireCooldownRollOverrideForTest >= 0
            ? _lunarAi003DrakomireCooldownRollOverrideForTest
            : GD.RandRange(0,
                LunarAi003DrakomireCooldownRollCount - 1);
        var preCtx = new LunarAi003DrakomirePreContext
        {
            TargetAvailable = targetValid,
            ToTargetCenterPx = toTargetCenterPx,
            TargetCenterLineOfSight = centerLineOfSight,
            ActiveSolarFlareCount = CountActiveLunarAi009SolarFlares(),
            JustHit = justHit,
            OnFloor = onFloor,
            CooldownRoll10 = roll,
        };
        LunarAi003DrakomirePreResult pre =
            StepLunarAi003DrakomirePreAi(_lunarAi003DrakomireState, in preCtx);
        _lunarAi003DrakomireState = pre.State;
        if (pre.ChargeTriggered) _lunarAi003DrakomireChargeTriggers++;
        if (pre.FlareCapReached) _lunarAi003DrakomireFlareCapHits++;
        if (pre.CooldownReset) _lunarAi003DrakomireCooldownRolls++;
        if (pre.SpawnFlareTriggered)
        {
            _lunarAi003DrakomireLastFlareOffsetPx = pre.SpawnFlareOffsetPx;
            _lunarAi003DrakomireLastDustOffsetPx = pre.DustOffsetPx;
            SpawnLunarAi009SolarFlareAt(
                GlobalPosition +
                    pre.SpawnFlareOffsetPx * Enemy.Ai003FighterPixel,
                target, main);
        }
        _lunarAi003DrakomireGrounded = onFloor;
        if (pre.ShortCircuit)
        {
            MoveLunarAi003DrakomireState(ref _lunarAi003DrakomireState,
                allowStepUp: false, Vector3.Zero, radius, onFloor,
                stepPossible: false);
            return;
        }

        bool night = main?.DayCycleNode?.IsNight == true;
        bool topAboveSurface = LunarAi003DrakomireTopAboveWorldSurface();
        bool dayAboveSurface = !night && topAboveSurface;
        bool graveyard = main?.Graveyard?.ZoneActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool goodWorld = WorldPlan.GetGoodWorld;
        bool discouraged = dayAboveSurface && !graveyard && !eclipse &&
            !_lunarAi003DrakomireProfile.DayDiscouragedImmune;

        Vector3 heading = DrakomireNormalize(
            _lunarAi003DrakomireState.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f
                ? targetHeading
                : Vector3.Right;
        Vector3 probeHeading = heading;
        if (_lunarAi003DrakomireState.Ai3 <
                Enemy.Ai003FighterStuckThresholdTicks &&
            !discouraged && targetValid &&
            targetHeading.LengthSquared() > 0.000001f)
            probeHeading = targetHeading;

        ProbeLunarAi003DrakomireAhead(probeHeading, radius,
            out bool footSolid, out bool torsoBlocked, out bool headBlocked,
            out bool aboveHeadBlocked, out bool stepPossible,
            out bool ledgeNoFloor);

        bool expert = main?.WorldDifficulty is "Expert" or "Master" or "Legendary";
        bool expertJump = false;
        if (targetValid && expert && onFloor &&
            horizontalDistancePx <
                Enemy.Ai003FighterExpertHorizontalLimitPx &&
            playerBottom > selfTop)
        {
            float verticalGapPx = (playerBottom - selfTop) /
                Enemy.Ai003FighterPixel;
            if (verticalGapPx > 0f &&
                verticalGapPx <
                    Enemy.Ai003FighterExpertVerticalLimitPx &&
                centerLineOfSight)
                expertJump = true;
        }

        var fluids = main?.FluidSystem;
        bool wet = fluids != null && (
            fluids.GetFluidAt(GlobalPosition) != FluidType.None ||
            fluids.GetFluidAt(GlobalPosition -
                Vector3.Up * (halfHeight * 0.8f)) != FluidType.None ||
            fluids.GetFluidAt(GlobalPosition +
                Vector3.Up * (halfHeight * 0.8f)) != FluidType.None);
        float maxHealth = Health != null ? Mathf.Max(1, Health.MaxHealth) : 1;
        float lifeFraction = Health != null
            ? Mathf.Clamp((float)Health.CurrentHealth / maxHealth, 0f, 1f)
            : 1f;

        var ctx = new Enemy.Ai003FighterContext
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
            DoorLocked = false,
            BloodMoon = bloodMoon,
            GoodWorld = goodWorld,
            DoorGraveyardSkipReset = false,
            InsideUnbreakableWalls = false,
            ExpertMode = expert,
            Wet = wet,
            LifeFraction = lifeFraction,
            RemixWorld = WorldPlan.RemixTerrainActive,
        };

        _lunarAi003DrakomireState = Enemy.StepAi003FighterState(
            _lunarAi003DrakomireState, _lunarAi003DrakomireProfile, ctx);
        if (_lunarAi003DrakomireState.DespawnEncouraged)
            RequestLunarDespawnEncourage(10);
        UpdateLunarAi003DrakomireHidden();

        Vector3 stateHeading = DrakomireNormalize(
            _lunarAi003DrakomireState.Heading);
        if (stateHeading.LengthSquared() < 0.000001f)
            stateHeading = heading;
        MoveLunarAi003DrakomireState(ref _lunarAi003DrakomireState,
            allowStepUp: true, stateHeading, radius, onFloor, stepPossible);
    }

    private void SpawnLunarAi009SolarFlareAt(Vector3 worldPosition,
        Player? target, Main? main)
    {
        var spawner = main?.SpawnManager;
        if (spawner == null) return;
        var flare = spawner.SpawnLunarEnemy("SolarFlare", worldPosition, "");
        if (flare == null) return;
        if (target != null && GodotObject.IsInstanceValid(target))
            flare.Player = target;
        _lunarAi003DrakomireFlaresSpawned++;
    }

    private void MoveLunarAi003DrakomireState(
        ref Enemy.Ai003FighterState state, bool allowStepUp,
        Vector3 stepHeading, float radius, bool onFloor, bool stepPossible)
    {
        if (allowStepUp && onFloor && stepPossible &&
            state.VelocityPx.Y <= 0.001f)
        {
            Vector3 heading = DrakomireNormalize(stepHeading);
            if (heading.LengthSquared() < 0.000001f) heading = Vector3.Right;
            float along = DrakomireHorizontal(state.VelocityPx)
                .Dot(heading);
            if (along > 0.05f)
            {
                GlobalPosition += Vector3.Up *
                    (Constants.BlockSize + 0.02f) +
                    heading * (radius + 0.08f);
                _lunarAi003DrakomireStepUps++;
            }
        }

        Vector3 motion = state.VelocityPx * Enemy.Ai003FighterPixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (normal.Y > 0.5f && state.VelocityPx.Y <= 0f)
                state.VelocityPx.Y = 0f;
            else if (normal.Y < -0.5f && state.VelocityPx.Y > 0f)
                state.VelocityPx.Y = 0f;
            else
            {
                Vector3 normalHorizontal =
                    DrakomireHorizontal(normal);
                if (normalHorizontal.LengthSquared() > 0.01f)
                {
                    normalHorizontal = normalHorizontal.Normalized();
                    Vector3 horizontal = DrakomireHorizontal(
                        state.VelocityPx);
                    float into = horizontal.Dot(normalHorizontal);
                    if (into < 0f)
                    {
                        horizontal -= normalHorizontal * into;
                        state.VelocityPx.X = horizontal.X;
                        state.VelocityPx.Z = horizontal.Z;
                    }
                }
            }
        }
        Velocity = state.VelocityPx *
            (Enemy.Ai003FighterPixel * 60f);
    }

    public void ResetLunarAi003DrakomireStateForTest()
    {
        Vector3 heading = Vector3.Right;
        Player? target = ResolveLunarAi003DrakomirePlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                heading = flat.Normalized();
        }
        _lunarAi003DrakomireState = new Enemy.Ai003FighterState
        {
            Heading = heading,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _lunarAi003DrakomireAccumulator = 0f;
        _lunarAi003DrakomireJustHit = false;
        _lunarAi003DrakomireHasLastPos = false;
        _lunarAi003DrakomireLastPos = GlobalPosition;
        _lunarAi003DrakomireGrounded = true;
        _lunarAi003DrakomireStepUps = 0;
        _lunarAi003DrakomireChargeTriggers = 0;
        _lunarAi003DrakomireFlaresSpawned = 0;
        _lunarAi003DrakomireFlareCapHits = 0;
        _lunarAi003DrakomireCooldownRolls = 0;
        _lunarAi003DrakomireHidden = false;
        _lunarAi003DrakomireLastFlareOffsetPx = Vector3.Zero;
        _lunarAi003DrakomireLastDustOffsetPx = Vector3.Zero;
        ApplyLunarAi003DrakomireVisibility(false);
    }

    public void SetLunarAi003DrakomireStateForTest(float ai0, float ai1,
        float ai2, float ai3, Vector3 velocityPx) =>
        SetLunarAi003DrakomireStateWithHeadingForTest(
            ai0, ai1, ai2, ai3, velocityPx, Vector3.Right);

    public void SetLunarAi003DrakomireStateWithHeadingForTest(float ai0,
        float ai1, float ai2, float ai3, Vector3 velocityPx,
        Vector3 heading)
    {
        _lunarAi003DrakomireState.Ai0 = ai0;
        _lunarAi003DrakomireState.Ai1 = ai1;
        _lunarAi003DrakomireState.Ai2 = ai2;
        _lunarAi003DrakomireState.Ai3 = ai3;
        _lunarAi003DrakomireState.VelocityPx = velocityPx;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = heading;
            h.Y = 0f;
            if (h.LengthSquared() > 0.0001f)
            {
                _lunarAi003DrakomireState.Heading = h.Normalized();
                _lunarAi003DrakomireState.FacingSign =
                    _lunarAi003DrakomireState.Heading.X < 0f ? -1 : 1;
            }
        }
    }

    public void SetLunarAi003DrakomireCooldownRollForTest(int roll) =>
        _lunarAi003DrakomireCooldownRollOverrideForTest = roll;

    public void AdvanceLunarAi003DrakomireForTest(int ticks)
    {
        if (!_lunarAi003DrakomireActive || IsDead) return;
        var target = ResolveLunarAi003DrakomirePlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            bool justHit = _lunarAi003DrakomireJustHit;
            _lunarAi003DrakomireJustHit = false;
            StepLunarAi003DrakomireTick(target, justHit);
        }
    }
}
