using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_024 (NPC.cs 21406-21576) for critter birds and owls: Bird 74,
/// Blue Jay (BirdBlue) 297, Cardinal (BirdRed) 298, GoldBird 442, Owl 611,
/// parrots/cockatiels 671-675 and OwlMimic 689. Pure state math uses
/// vanilla screen-space pixels (X right, Y down). The runtime maps X to world X
/// and screen Y to -world Y (2D side-view plane); Z stays fixed.
/// BirdThatCanPoop set (NPCID.Sets): 442 and 671..675 use Projectile 1080.
/// </summary>
public partial class AmbientCritter
{
    public const float Ai024Pixel = 1f / 32f;
    public const float Ai024Gravity = 0.3f;
    public const float Ai024PlayerWidthPx = 20f;
    public const float Ai024PlayerHeightPx = 42f;
    public const float Ai024FlightAccel = 0.1f;
    public const float Ai024MaxFallPx = 10f;
    public const float Ai024WalkSpeedPx = 3f;
    public const float Ai024ParrotSpeedPx = 4f;
    public const float Ai024DownScanTiles = 15f;
    public const float Ai024NearScanTiles = 5f;
    public const int Ai024Owl = 611;
    public const int Ai024OwlMimic = 689;
    public const int Ai024DemonEyeOwl = 317;

    public struct Ai024State
    {
        public int Ai0;              // 0 perched/ground, 1 flying, 2 landing descent
        public int Ai1;              // wet resets to 0
        public int LocalAi0;         // first owl/mimic tick takeoff latch
        public int LocalAi3;         // one-shot poop latch
        public int Direction;
        public int SpriteDirection;
        public float VelocityXPx;
        public float VelocityYPx;
        public float OldVelocityXPx;
        public float OldVelocityYPx;
        public bool CollideX;
        public bool CollideY;
        public bool Wet;
        public bool NoGravity;
        public bool SpawnsDropping;
        public bool TransformsToDemonEyeOwl;
    }

    public struct Ai024Context
    {
        public bool TargetAlive;
        public bool InsidePlayer100Rect;
        public bool LifeBelowMax;
        public bool IsRaining;
        public bool IsDay;
        public bool IsNight;
        public bool PlayerWithin80Px;
        public bool HasLineOfSightToPlayer;
        public bool TownNpcPerchCondition;
        public bool SameTypeNeighborPerchFlight;
        public bool PoopCondition;
        public bool PoopRollSuccess;
        public bool ColumnBlocked;
        public bool ColumnNearBlocked;
    }

    public static bool IsAi024NpcId(int npcId) =>
        npcId is 74 or 297 or 298 or 442 or 611 or 671 or 672 or 673 or 674 or 675 or 689;

    public static bool IsAi024Type(string typeId) => Ai024NpcId(typeId) != 0;

    public static int Ai024NpcId(string typeId) => typeId switch
    {
        "Bird" => 74,
        "BirdBlue" => 297,
        "BirdRed" => 298,
        "GoldBird" => 442,
        "Owl" => 611,
        "ScarletMacaw" => 671,
        "BlueMacaw" => 672,
        "Toucan" => 673,
        "YellowCockatiel" => 674,
        "GrayCockatiel" => 675,
        "OwlMimic" => 689,
        _ => 0,
    };

    public static bool IsOwlOrMimic(int npcId) =>
        npcId is Ai024Owl or Ai024OwlMimic;

    public static float Ai024MaxSpeedPx(int npcId) =>
        npcId is 671 or 672 or 673 or 674 or 675
            ? Ai024ParrotSpeedPx
            : Ai024WalkSpeedPx;

    public static bool IsBirdThatCanPoop(int npcId) =>
        npcId is 442 or 671 or 672 or 673 or 674 or 675;

    public static float Ai024NpcWidthPx(int npcId) =>
        IsOwlOrMimic(npcId) ? 18f : 14f;

    public static float Ai024NpcHeightPx(int npcId) =>
        IsOwlOrMimic(npcId) ? 34f : 14f;

    public static Ai024State InitialAi024State(int direction = 1) => new()
    {
        Ai0 = 0,
        Ai1 = 0,
        LocalAi0 = 0,
        LocalAi3 = 0,
        Direction = direction == 0 ? 1 : direction,
        SpriteDirection = direction == 0 ? 1 : direction,
        NoGravity = true,
    };

    /// <summary>
    /// One fixed 60 Hz AI_024 tick. Matches NPC.cs 21406-21576 branch order
    /// before NPC.Update gravity and tile collision. Collision bounce consumes
    /// the CollideX/CollideY flags produced by the previous collision pass; the
    /// caller recomputes them after moving.
    /// </summary>
    public static Ai024State StepAi024State(Ai024State state, int npcId,
        in Ai024Context ctx, int poopRollValue = -1)
    {
        state.SpawnsDropping = false;
        state.TransformsToDemonEyeOwl = false;
        bool owl = IsOwlOrMimic(npcId);

        // BirdThatCanPoop: ai[0]==1, localAI[3]==0, player horizontal overlap,
        // player top below bird bottom, LOS and RollOnlyBadLuckExtreme(50)==0.
        if (state.Ai0 == 1 && IsBirdThatCanPoop(npcId) &&
            state.LocalAi3 == 0 && ctx.PoopCondition &&
            (ctx.PoopRollSuccess || poopRollValue == 0))
        {
            state.LocalAi3 = 1;
            state.SpawnsDropping = true;
        }

        state.NoGravity = true;
        if (owl)
        {
            // OwlMimic 689 at night within 80 px + LOS transforms into 317.
            if (npcId == Ai024OwlMimic && ctx.IsNight &&
                ctx.PlayerWithin80Px && ctx.HasLineOfSightToPlayer)
            {
                state.TransformsToDemonEyeOwl = true;
                return state;
            }
            if (state.LocalAi0 == 0)
            {
                state.Ai0 = 1;
                state.LocalAi0 = 1;
            }
            else if (state.Ai0 == 1 && !ctx.IsRaining && !ctx.IsDay)
            {
                if (ctx.TownNpcPerchCondition)
                    state.Ai0 = 2;
                if (ctx.SameTypeNeighborPerchFlight)
                    state.Ai0 = 1;
            }
        }

        if (state.Ai0 == 0)
        {
            state.NoGravity = false;
            if (owl && (ctx.IsRaining || ctx.IsDay))
                state.Ai0 = 1;
            // releaseOwner is 255 in single player; non-255, any horizontal
            // speed, upward speed or down speed > 0.3 forces takeoff.
            if (state.VelocityXPx != 0f || state.VelocityYPx < 0f ||
                state.VelocityYPx > 0.3f)
            {
                state.Ai0 = 1;
                state.Direction = -state.Direction;
            }
            else if (!owl)
            {
                if (ctx.InsidePlayer100Rect || ctx.LifeBelowMax)
                {
                    state.Ai0 = 1;
                    state.VelocityYPx -= 6f;
                    state.Direction = -state.Direction;
                }
            }
        }
        else if (state.Ai0 == 2)
        {
            state.VelocityXPx *= 0.98f;
            if (state.VelocityYPx == 0f)
            {
                state.Ai0 = 0;
                state.VelocityXPx = 0f;
            }
            state.VelocityYPx += 0.05f;
            if (state.VelocityYPx > 2f)
                state.VelocityYPx = 2f;
        }
        else if (ctx.TargetAlive)
        {
            float maxSpeed = Ai024MaxSpeedPx(npcId);
            if (state.CollideX)
            {
                state.Direction *= -1;
                state.VelocityXPx = state.OldVelocityXPx * -0.5f;
                if (state.Direction == -1 && state.VelocityXPx > 0f &&
                    state.VelocityXPx < maxSpeed - 1f)
                    state.VelocityXPx = maxSpeed - 1f;
                if (state.Direction == 1 && state.VelocityXPx < 0f &&
                    state.VelocityXPx > -maxSpeed + 1f)
                    state.VelocityXPx = -maxSpeed + 1f;
            }
            if (state.CollideY)
            {
                state.VelocityYPx = state.OldVelocityYPx * -0.5f;
                if (state.VelocityYPx > 0f && state.VelocityYPx < 1f)
                    state.VelocityYPx = 1f;
                if (state.VelocityYPx < 0f && state.VelocityYPx > -1f)
                    state.VelocityYPx = -1f;
            }
            if (state.Direction == -1 && state.VelocityXPx > -maxSpeed)
            {
                state.VelocityXPx -= Ai024FlightAccel;
                if (state.VelocityXPx > maxSpeed)
                    state.VelocityXPx -= Ai024FlightAccel;
                else if (state.VelocityXPx > 0f)
                    state.VelocityXPx -= 0.05f;
                if (state.VelocityXPx < -maxSpeed)
                    state.VelocityXPx = -maxSpeed;
            }
            else if (state.Direction == 1 && state.VelocityXPx < maxSpeed)
            {
                state.VelocityXPx += Ai024FlightAccel;
                if (state.VelocityXPx < -maxSpeed)
                    state.VelocityXPx += Ai024FlightAccel;
                else if (state.VelocityXPx < 0f)
                    state.VelocityXPx += 0.05f;
                if (state.VelocityXPx > maxSpeed)
                    state.VelocityXPx = maxSpeed;
            }
            // 15-tile downward column scan one tile ahead in Direction:
            // no solid/liquid -> descend (+0.05); blocked -> rise (-0.1);
            // solid/liquid within first 5 tiles -> extra rise (-0.2).
            if (!ctx.ColumnBlocked)
                state.VelocityYPx += 0.05f;
            else
                state.VelocityYPx -= 0.1f;
            if (ctx.ColumnNearBlocked)
                state.VelocityYPx -= 0.2f;
            if (state.VelocityYPx > 2f)
                state.VelocityYPx = 2f;
            if (state.VelocityYPx < -4f)
                state.VelocityYPx = -4f;
        }
        // Collision flags are consumed by this AI tick.
        state.CollideX = false;
        state.CollideY = false;

        if (state.Wet)
        {
            state.Ai1 = 0;
            if (state.VelocityYPx > 0f)
                state.VelocityYPx *= 0.95f;
            state.VelocityYPx -= 0.5f;
            if (state.VelocityYPx < -4f)
                state.VelocityYPx = -4f;
        }
        return state;
    }

    /// <summary>NPC.Update gravity after AI when noGravity is false.</summary>
    public static float Ai024ApplyGravity(float velocityYPx)
    {
        velocityYPx += Ai024Gravity;
        if (velocityYPx > Ai024MaxFallPx)
            velocityYPx = Ai024MaxFallPx;
        return velocityYPx;
    }

    public static bool Ai024RectsOverlap(float ax0, float ay0, float ax1,
        float ay1, float bx0, float by0, float bx1, float by1) =>
        ax0 < bx1 && ax1 > bx0 && ay0 < by1 && ay1 > by0;

    private bool _isAi024;
    private Ai024State _ai024;
    private float _ai024TickAccumulator;
    private float _ai024Z;
    private bool _ai024Initialized;
    private bool _ai024TransformedToEnemy;
    private int _ai024PoopRollOverride = -1;

    public bool IsAi024ForTest => _isAi024;
    public int Ai024Ai0 => _ai024.Ai0;
    public int Ai024Ai1 => _ai024.Ai1;
    public int Ai024LocalAi0 => _ai024.LocalAi0;
    public int Ai024LocalAi3 => _ai024.LocalAi3;
    public int Ai024Direction => _ai024.Direction;
    public float Ai024VelocityXPx => _ai024.VelocityXPx;
    public float Ai024VelocityYPx => _ai024.VelocityYPx;
    public bool Ai024Wet => _ai024.Wet;
    public int Ai024PoopShotsSpawned { get; private set; }
    public bool Ai024TransformedToEnemy => _ai024TransformedToEnemy;
    public int Ai024TicksProcessed { get; private set; }
    public int Ai024PoopRollOverrideForTest
    {
        get => _ai024PoopRollOverride;
        set => _ai024PoopRollOverride = value;
    }

    public void SetAi024PoopRollOverrideForTest(int value) =>
        _ai024PoopRollOverride = value;

    public void SetAi024StateForTest(int ai0, int ai1, int direction,
        float vx, float vy, int localAi3 = 0)
    {
        _ai024.Ai0 = ai0;
        _ai024.Ai1 = ai1;
        _ai024.Direction = direction == 0 ? 1 : direction;
        _ai024.SpriteDirection = _ai024.Direction;
        _ai024.VelocityXPx = vx;
        _ai024.VelocityYPx = vy;
        _ai024.LocalAi3 = localAi3;
        _ai024.CollideX = false;
        _ai024.CollideY = false;
        _ai024.OldVelocityXPx = 0f;
        _ai024.OldVelocityYPx = 0f;
    }

    public void AdvanceAi024ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead && !_ai024TransformedToEnemy; i++)
            StepAi024RuntimeTick();
    }

    private void InitializeAi024Runtime()
    {
        _isAi024 = true;
        _ai024 = InitialAi024State(1);
        _ai024Z = GlobalPosition.Z;
        _ai024Initialized = true;
    }

    private int Ai024NpcIdRuntime() => Ai024NpcId(TypeId);

    private void StepAi024RuntimeTick()
    {
        if (IsDead || _ai024TransformedToEnemy) return;
        int npcId = Ai024NpcIdRuntime();
        if (npcId == 0) return;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        var target = Player;
        if (target == null)
        {
            var players = GetTree()?.GetNodesInGroup("player");
            if (players != null && players.Count > 0)
                target = players[0] as Player;
        }
        bool targetAlive = target != null && GodotObject.IsInstanceValid(target) &&
            !target.IsDead;
        float px = Ai024Pixel;
        float w = Ai024NpcWidthPx(npcId);
        float h = Ai024NpcHeightPx(npcId);
        float cx = GlobalPosition.X / px;
        float cy = -GlobalPosition.Y / px;
        float birdLeft = cx - w * 0.5f;
        float birdRight = cx + w * 0.5f;
        float birdTop = cy - h * 0.5f;
        float birdBottom = cy + h * 0.5f;
        float playerLeft = 0f, playerRight = 0f, playerTop = 0f, playerBottom = 0f;
        float dx = 99999f, dy = 0f;
        bool inside100 = false;
        bool within80 = false;
        bool los = false;
        bool poopCondition = false;
        if (targetAlive && target != null)
        {
            float tcx = target.GlobalPosition.X / px;
            float tcy = -target.GlobalPosition.Y / px;
            playerLeft = tcx - Ai024PlayerWidthPx * 0.5f;
            playerRight = tcx + Ai024PlayerWidthPx * 0.5f;
            playerTop = tcy - Ai024PlayerHeightPx * 0.5f;
            playerBottom = tcy + Ai024PlayerHeightPx * 0.5f;
            dx = tcx - cx;
            dy = tcy - cy;
            inside100 = Ai024RectsOverlap(
                birdLeft - 100f, birdTop - 100f, birdRight + 100f, birdBottom + 100f,
                playerLeft, playerTop, playerRight, playerBottom);
            within80 = Mathf.Sqrt(dx * dx + dy * dy) < 80f;
            los = Ai024HasLineOfSight(main, target.GlobalPosition);
            poopCondition = cx >= playerLeft && cx <= playerRight &&
                playerTop > birdBottom && los;
        }
        bool townPerch = false;
        bool neighborFlight = false;
        if (npcId is Ai024Owl or Ai024OwlMimic && main != null)
        {
            townPerch = Ai024TownPerchCondition(main);
            neighborFlight = Ai024SameTypeNeighborCondition(npcId);
        }
        var ctx = new Ai024Context
        {
            TargetAlive = targetAlive,
            InsidePlayer100Rect = inside100,
            LifeBelowMax = Health != null && Health.CurrentHealth < Health.MaxHealth,
            IsRaining = main?.WorldEvents?.IsRaining == true ||
                main?.DayCycleNode?.RainActive == true,
            IsDay = main != null && !main.IsNight,
            IsNight = main?.IsNight == true,
            PlayerWithin80Px = within80,
            HasLineOfSightToPlayer = los,
            TownNpcPerchCondition = townPerch,
            SameTypeNeighborPerchFlight = neighborFlight,
            PoopCondition = poopCondition,
            PoopRollSuccess = RollAi024PoopLuck(target),
            ColumnBlocked = false,
            ColumnNearBlocked = false,
        };
        if (_ai024.Ai0 == 1 && targetAlive)
            QueryAi024Column(main, npcId, h, _ai024.Direction,
                out ctx.ColumnBlocked, out ctx.ColumnNearBlocked);
        int poopRoll = _ai024PoopRollOverride;
        var step = StepAi024State(_ai024, npcId, ctx, poopRoll);
        _ai024 = step;
        Ai024TicksProcessed++;
        if (_ai024.TransformsToDemonEyeOwl)
        {
            TransformAi024ToDemonEyeOwl(main);
            return;
        }
        if (_ai024.SpawnsDropping)
        {
            SpawnAi024Dropping(main, target, targetAlive);
        }
        if (!_ai024.NoGravity)
            _ai024.VelocityYPx = Ai024ApplyGravity(_ai024.VelocityYPx);
        ResolveAi024Movement(main, npcId, w, h);
        _ai024.Wet = IsWet();
        // Keep the engine body motionless; AI_024 writes our exact pixel state.
        Velocity = Vector3.Zero;
        _ai024Z = GlobalPosition.Z;
        if (Mathf.Abs(_ai024.VelocityXPx) > 0.01f)
        {
            _heading = new Vector3(_ai024.Direction, 0f, 0f);
        }
        Update3dAnimation(1f / 60f);
    }

    private void AdvanceAi024Runtime(float delta)
    {
        if (!_ai024Initialized || _ai024TransformedToEnemy) return;
        _ai024TickAccumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai024TickAccumulator);
        _ai024TickAccumulator -= steps;
        for (int i = 0; i < steps && !IsDead && !_ai024TransformedToEnemy; i++)
            StepAi024RuntimeTick();
    }

    private bool RollAi024PoopLuck(Player? target)
    {
        if (_ai024PoopRollOverride >= 0)
            return _ai024PoopRollOverride == 0;
        if (target == null || !GodotObject.IsInstanceValid(target)) return false;
        float luck = target.Luck;
        // Luck.RollOnlyBadLuckExtreme(50): only negative luck can trigger, then
        // Main.rand.Next(50 / 10) == 0 (range 5 -> 20%).
        if (luck < 0f && GD.Randf() < -luck)
            return GD.RandRange(0, 50 / 10 - 1) == 0;
        return false;
    }

    private void ResolveAi024Movement(Main? main, int npcId, float w, float h)
    {
        float oldVx = _ai024.VelocityXPx;
        float oldVy = _ai024.VelocityYPx;
        bool hitX = false;
        bool hitY = false;
        float px = Ai024Pixel;
        Vector3 pos = GlobalPosition;
        float stepX = _ai024.VelocityXPx * px;
        float stepY = -_ai024.VelocityYPx * px;
        Vector3 nextX = pos + new Vector3(stepX, 0f, 0f);
        if (Mathf.Abs(stepX) > 1e-7f &&
            Ai024BoxHitsSolid(main, nextX, w, h))
        {
            hitX = true;
            _ai024.VelocityXPx = 0f;
        }
        else
        {
            pos = nextX;
        }
        Vector3 nextY = pos + new Vector3(0f, stepY, 0f);
        if (Mathf.Abs(stepY) > 1e-7f &&
            Ai024BoxHitsSolid(main, nextY, w, h))
        {
            hitY = true;
            _ai024.VelocityYPx = 0f;
        }
        else
        {
            pos = nextY;
        }
        pos.Z = _ai024Z;
        GlobalPosition = pos;
        _ai024.OldVelocityXPx = oldVx;
        _ai024.OldVelocityYPx = oldVy;
        _ai024.CollideX = hitX;
        _ai024.CollideY = hitY;
    }

    private static bool Ai024BoxHitsSolid(Main? main, Vector3 worldCenter,
        float widthPx, float heightPx)
    {
        if (main?.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(worldCenter);
        // Terrain local units are tiles (16 pixels = 1 tile).
        float halfW = widthPx * 0.5f / 16f;
        float halfH = heightPx * 0.5f / 16f;
        int minX = Mathf.FloorToInt(local.X - halfW + 0.0001f);
        int maxX = Mathf.FloorToInt(local.X + halfW - 0.0001f);
        int minY = Mathf.FloorToInt(local.Y - halfH + 0.0001f);
        int maxY = Mathf.FloorToInt(local.Y + halfH - 0.0001f);
        int minZ = Mathf.FloorToInt(local.Z - halfW + 0.0001f);
        int maxZ = Mathf.FloorToInt(local.Z + halfW - 0.0001f);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    int model = (int)tool.GetVoxel(new Vector3I(x, y, z));
                    if (Blocks.IsSolidModel(model)) return true;
                }
        return false;
    }

    private void QueryAi024Column(Main? main, int npcId,
        float heightPx, int direction,
        out bool blocked, out bool nearBlocked)
    {
        blocked = false;
        nearBlocked = false;
        if (main?.Terrain == null) return;
        float px = Ai024Pixel;
        float worldX = GlobalPosition.X + direction * 0.5f;
        float worldBottomY = GlobalPosition.Y - (heightPx * 0.5f) * px;
        Vector3 local = main.Terrain.ToLocal(
            new Vector3(worldX, worldBottomY, GlobalPosition.Z));
        int tileX = Mathf.FloorToInt(local.X);
        int tileBottom = Mathf.FloorToInt(local.Y);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return;
        var fluids = main.FluidSystem;
        for (int i = 0; i < (int)Ai024DownScanTiles; i++)
        {
            // Screen-down is decreasing world/local Y in Godot.
            int tileY = tileBottom - i;
            Vector3 voxelCenterWorld = new(
                (tileX + 0.5f) * Constants.BlockSize,
                (tileY + 0.5f) * Constants.BlockSize,
                (Mathf.FloorToInt(local.Z) + 0.5f) * Constants.BlockSize);
            int model = (int)tool.GetVoxel(new Vector3I(tileX, tileY,
                Mathf.FloorToInt(local.Z)));
            bool liquid = fluids != null &&
                fluids.GetFluidAt(voxelCenterWorld) != FluidType.None;
            if (Blocks.IsSolidModel(model) || liquid)
            {
                blocked = true;
                if (i < (int)Ai024NearScanTiles)
                    nearBlocked = true;
                break;
            }
        }
    }

    private bool Ai024HasLineOfSight(Main? main, Vector3 targetWorld)
    {
        if (main?.Terrain == null) return true;
        Vector3 origin = GlobalPosition;
        Vector3 delta = targetWorld - origin;
        float dist = delta.Length();
        if (dist < 0.0001f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        var hit = tool.Raycast(origin, delta / dist, dist);
        if (hit == null) return true;
        // Ignore a hit within the bird's own body radius.
        return hit.Distance > (Ai024NpcHeightPx(Ai024NpcIdRuntime()) * 0.25f * Ai024Pixel);
    }

    private bool Ai024TownPerchCondition(Main main)
    {
        foreach (Node node in GetTree().GetNodesInGroup("npc"))
        {
            if (node is not entities.npcs.Npc town ||
                !GodotObject.IsInstanceValid(town) || town.IsDead) continue;
            // Town NPCs only; skip enemy-like NPCs (none should be in npc group).
            float dx = town.GlobalPosition.X - GlobalPosition.X;
            if (Mathf.Abs(dx) >= 96f * Ai024Pixel) continue;
            float screenDy = -(town.GlobalPosition.Y - GlobalPosition.Y) / Ai024Pixel;
            if (screenDy <= 32f || screenDy >= 320f) continue;
            if (!Ai024HasLineOfSight(main, town.GlobalPosition))
                return true;
        }
        return false;
    }

    private bool Ai024SameTypeNeighborCondition(int npcId)
    {
        foreach (Node node in GetTree().GetNodesInGroup("ambient_critters"))
        {
            if (node is not AmbientCritter other || ReferenceEquals(other, this) ||
                !GodotObject.IsInstanceValid(other) || other.IsDead) continue;
            if (Ai024NpcId(other.TypeId) != npcId) continue;
            if (Mathf.Abs(other.GlobalPosition.X - GlobalPosition.X) >=
                320f * Ai024Pixel) continue;
            int otherAi0 = other.IsAi024ForTest ? other.Ai024Ai0 : 0;
            if (otherAi0 != 1) return true;
        }
        return false;
    }

    private void SpawnAi024Dropping(Main? main, Player? target, bool targetAlive)
    {
        if (main == null || target == null || !targetAlive ||
            main.Network?.IsClient == true) return;
        // Projectile.NewProjectile(player.Center.X, base.Center.Y, 0, 0, 1080)
        Vector3 origin = new(
            target.GlobalPosition.X,
            GlobalPosition.Y,
            GlobalPosition.Z);
        var proj = BirdDroppingsProjectile.Spawn(main, target, origin);
        if (proj != null)
            Ai024PoopShotsSpawned++;
    }

    private void TransformAi024ToDemonEyeOwl(Main? main)
    {
        if (_ai024TransformedToEnemy || main?.SpawnManager == null) return;
        _ai024TransformedToEnemy = true;
        string previous = TypeId;
        FormTransformCount++;
        LastTransformFrom = previous;
        LastTransformTo = "DemonEyeOwl";
        main.SpawnManager.SpawnMinion("DemonEyeOwl", GlobalPosition);
        QueueFree();
    }
}
