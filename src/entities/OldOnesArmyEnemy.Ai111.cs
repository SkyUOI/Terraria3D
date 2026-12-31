using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla NPC 578 Etherian Lightning Bug AI_111_DD2LightningBug
/// (NPC.cs SetDefaults 14048-14064, AI_111 55739-55910). 2D screen pixels
/// (+X right, +Y down) map to world +X / -Y with a fixed spawn Z plane; tile
/// row ty maps to voxel cell Y = -ty - 1. The 578 override uses:
/// - Spawn fade: localAI[1] 0..60, alpha starts 255 when localAI[1]==0,
///   -5/tick, DD2_EtherianPortalSpawnEnemy at localAI[1]==30.
/// - Separation: active same-type 578 within Manhattan 30 px of top-left
///   nudges velocity +/-0.1 per axis (flag2=true for 578).
/// - Aim center = base.Center + (-spriteDirection*20, +10) using old
///   spriteDirection; rotation = |velocity.X|*direction*0.1.
/// - Desired vector = SafeNormalize(target - aimCenter, (0,1)) * 4.
/// - If distance > 200 px or no collision line: velocity =
///   (velocity*19 + desired)/20 (num3=20). Else if vector4.Y < 50:
///   velocity.Y -= 0.03. Else with localAI[0] >= 0: velocity *= 0.96 and if
///   speed < 1 increment localAI[0]; at 5 reset to -30, set
///   direction=spriteDirection=sign(desired.X), randomize
///   vector4 + Random(-25,25), scale X/Y by 1+Next(-20,21)*0.005, normalize
///   *10, scale X/Y by 1+Next(-20,21)/160 and fire Projectile 682 (damage 50,
///   knockback 0) from aimCenter with that velocity; localAI[0] increments from
///   negatives each tick.
/// - Upward lift: target center above base.Center or solid tile at base.Center
///   applies velocity.Y -= 0.2 clamped at -10.
/// - Position integrates velocity directly (noTileCollide, noGravity).
/// </summary>
public partial class OldOnesArmyEnemy
{
    public const int Ai111NpcId = 578;
    public const float Ai111Pixel = 0.03125f;
    public const float Ai111WidthPx = 30f;
    public const float Ai111HeightPx = 24f;
    public const float Ai111DesiredSpeedPx = 4f;
    public const float Ai111FarRangePx = 200f;
    public const int Ai111FarLerpDivisor = 20;
    public const float Ai111NearAimYThresholdPx = 50f;
    public const float Ai111NearUpAccelPx = 0.03f;
    public const float Ai111SlowDamp = 0.96f;
    public const float Ai111FireSpeedThresholdPx = 1f;
    public const int Ai111FireHoldTicks = 5;
    public const int Ai111FireCooldownTicks = 30;
    public const float Ai111AimOffsetXPx = 20f;
    public const float Ai111AimOffsetYPx = 10f;
    public const float Ai111RandomAimRangePx = 25f;
    public const int Ai111SpreadHalfRange = 20;
    public const float Ai111SpreadScale = 0.005f;
    public const float Ai111ShotSpeedPx = 10f;
    public const float Ai111SecondSpreadDivisor = 160f;
    public const float Ai111RotationScale = 0.1f;
    public const float Ai111SeparationPushPx = 0.1f;
    public const float Ai111SeparationDistancePx = 30f;
    public const int Ai111SpawnFadeTicks = 60;
    public const int Ai111SpawnSoundTick = 30;
    public const int Ai111AlphaStep = 5;
    public const float Ai111LiftAccelPx = 0.2f;
    public const float Ai111LiftMinVYPx = -10f;
    public const int Ai111ProjectileId = 682;
    public const int Ai111ProjectileDamageClassic = 50;
    public const float Ai111ProjectileLifeSeconds = 0.5f;
    public const float Ai111ProjectileRadiusPx = 5f;
    public const float Ai111ProjectileHitBuffSeconds = 5f;
    public const string Ai111ProjectileHitBuff = "WitheredWeapon";
    public const float Ai111ProjectileSpritePixel = 0.03125f;

    public struct Ai111State
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Rotation;
        public int Direction;
        public int SpriteDirection;
        public float LocalAi0;
        public float LocalAi1;
        public int Alpha;
    }

    public struct Ai111Context
    {
        public bool HasTarget;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public bool CanHit;
        public bool CenterTileSolid;
        public IReadOnlyList<Vector2>? SameTypePeerCentersPx;
    }

    public sealed class Ai111Events
    {
        public bool SpawnSound;
        public bool FireProjectile;
        public float FireOriginXPx;
        public float FireOriginYPx;
        public float FireVelocityXPx;
        public float FireVelocityYPx;

        public void Reset()
        {
            SpawnSound = false;
            FireProjectile = false;
            FireOriginXPx = 0f;
            FireOriginYPx = 0f;
            FireVelocityXPx = 0f;
            FireVelocityYPx = 0f;
        }
    }

    public delegate int Ai111NextInt(int minInclusive, int maxExclusive);
    public delegate float Ai111NextFloat();

    private bool _ai111Active;
    private Ai111State _ai111State;
    private float _ai111TickAccumulator;
    private float _ai111AnchorZ;
    private readonly Ai111Events _ai111Events = new();
    private readonly List<Vector2> _ai111Peers = [];

    public bool IsAi111LightningBug => _ai111Active;
    public Ai111State Ai111Snapshot => _ai111State;
    public float Ai111CenterXPx => _ai111State.CenterXPx;
    public float Ai111CenterYPx => _ai111State.CenterYPx;
    public float Ai111VelocityXPx => _ai111State.VelocityXPx;
    public float Ai111VelocityYPx => _ai111State.VelocityYPx;
    public float Ai111Rotation => _ai111State.Rotation;
    public int Ai111Direction => _ai111State.Direction;
    public int Ai111SpriteDirection => _ai111State.SpriteDirection;
    public float Ai111LocalAi0 => _ai111State.LocalAi0;
    public float Ai111LocalAi1 => _ai111State.LocalAi1;
    public int Ai111Alpha => _ai111State.Alpha;
    public int Ai111TicksProcessed { get; private set; }
    public int Ai111FireCount { get; private set; }
    public int Ai111SpawnSoundCount { get; private set; }
    public int Ai111ZapSoundCount { get; private set; }
    public float Ai111LastShotOriginXPx { get; private set; }
    public float Ai111LastShotOriginYPx { get; private set; }
    public float Ai111LastShotVelocityXPx { get; private set; }
    public float Ai111LastShotVelocityYPx { get; private set; }
    public int Ai111LastProjectileDamage { get; private set; }

    public static Ai111State InitialAi111State(float centerXPx, float centerYPx,
        int direction = 1) =>
        new()
        {
            CenterXPx = centerXPx,
            CenterYPx = centerYPx,
            Direction = direction,
            SpriteDirection = direction,
            Alpha = 0,
        };

    public static int ResolveAi111ProjectileDamage(string? difficulty)
    {
        // Projectile 682 damage 50 then HostileProjectileDamageMultiplier:
        // Journey 0.5, Classic 1, Expert 2, Master 3, Legendary 3.
        float multiplier = difficulty switch
        {
            "Journey" => 0.5f,
            "Classic" => 1f,
            "Expert" => 2f,
            "Master" => 3f,
            "Legendary" => 3f,
            _ => 1f,
        };
        return (int)(Ai111ProjectileDamageClassic * multiplier);
    }

    private static void Ai111SafeNormalize(float x, float y,
        float fallbackX, float fallbackY, out float nx, out float ny)
    {
        if (x == 0f && y == 0f)
        {
            nx = fallbackX;
            ny = fallbackY;
            return;
        }
        float len = MathF.Sqrt(x * x + y * y);
        if (len == 0f || float.IsNaN(len))
        {
            nx = fallbackX;
            ny = fallbackY;
            return;
        }
        nx = x / len;
        ny = y / len;
    }

    private void ConfigureAi111LightningBug(Vector3 worldPos)
    {
        _ai111Active = NpcId == Ai111NpcId;
        if (!_ai111Active) return;
        _ai111AnchorZ = worldPos.Z;
        _ai111State = InitialAi111State(
            worldPos.X / Ai111Pixel, -worldPos.Y / Ai111Pixel);
        _ai111TickAccumulator = 0f;
        _ai111Events.Reset();
        _ai111Peers.Clear();
        Ai111TicksProcessed = 0;
        Ai111FireCount = 0;
        Ai111SpawnSoundCount = 0;
        Ai111ZapSoundCount = 0;
        Ai111LastShotOriginXPx = 0f;
        Ai111LastShotOriginYPx = 0f;
        Ai111LastShotVelocityXPx = 0f;
        Ai111LastShotVelocityYPx = 0f;
        Ai111LastProjectileDamage = 0;
        IsFlying = true;
    }

    /// <summary>One fixed 60 Hz AI_111 type-578 tick (pure).</summary>
    public static Ai111State StepAi111State(Ai111State state,
        in Ai111Context ctx, Ai111NextInt nextInt, Ai111NextFloat nextFloat,
        Ai111Events events)
    {
        events.Reset();
        if (state.Direction == 0)
            state.Direction = 1;

        float aimCenterXPx = state.CenterXPx -
            state.SpriteDirection * Ai111AimOffsetXPx;
        float aimCenterYPx = state.CenterYPx + Ai111AimOffsetYPx;

        if (state.LocalAi1 == 0f)
            state.Alpha = 255;
        if (state.LocalAi1 == Ai111SpawnSoundTick)
            events.SpawnSound = true;
        if (state.LocalAi1 < Ai111SpawnFadeTicks)
        {
            state.LocalAi1 += 1f;
            state.Alpha -= Ai111AlphaStep;
            if (state.Alpha < 0)
                state.Alpha = 0;
        }

        if (ctx.SameTypePeerCentersPx != null)
        {
            foreach (Vector2 peer in ctx.SameTypePeerCentersPx)
            {
                float manhattan = MathF.Abs(state.CenterXPx - peer.X) +
                    MathF.Abs(state.CenterYPx - peer.Y);
                if (manhattan >= Ai111SeparationDistancePx)
                    continue;
                if (state.CenterXPx < peer.X)
                    state.VelocityXPx -= Ai111SeparationPushPx;
                else
                    state.VelocityXPx += Ai111SeparationPushPx;
                if (state.CenterYPx < peer.Y)
                    state.VelocityYPx -= Ai111SeparationPushPx;
                else
                    state.VelocityYPx += Ai111SeparationPushPx;
            }
        }

        state.Rotation = MathF.Abs(state.VelocityXPx) * state.Direction *
            Ai111RotationScale;
        state.SpriteDirection = state.Direction;

        float dx = ctx.TargetCenterXPx - aimCenterXPx;
        float dy = ctx.TargetCenterYPx - aimCenterYPx;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        Ai111SafeNormalize(dx, dy, 0f, 1f, out float nx, out float ny);
        float desiredX = nx * Ai111DesiredSpeedPx;
        float desiredY = ny * Ai111DesiredSpeedPx;

        if (state.LocalAi0 < 0f)
            state.LocalAi0 += 1f;

        if (dist > Ai111FarRangePx || !ctx.CanHit)
        {
            state.VelocityXPx =
                (state.VelocityXPx * (Ai111FarLerpDivisor - 1) + desiredX) /
                Ai111FarLerpDivisor;
            state.VelocityYPx =
                (state.VelocityYPx * (Ai111FarLerpDivisor - 1) + desiredY) /
                Ai111FarLerpDivisor;
        }
        else if (dy < Ai111NearAimYThresholdPx)
        {
            state.VelocityYPx -= Ai111NearUpAccelPx;
        }
        else if (state.LocalAi0 >= 0f)
        {
            state.VelocityXPx *= Ai111SlowDamp;
            state.VelocityYPx *= Ai111SlowDamp;
            float speed = MathF.Sqrt(
                state.VelocityXPx * state.VelocityXPx +
                state.VelocityYPx * state.VelocityYPx);
            if (speed < Ai111FireSpeedThresholdPx)
            {
                state.LocalAi0 += 1f;
                if (state.LocalAi0 >= Ai111FireHoldTicks)
                {
                    state.LocalAi0 = -Ai111FireCooldownTicks;
                    int newDirection = desiredX > 0f ? 1 : -1;
                    state.Direction = newDirection;
                    state.SpriteDirection = newDirection;

                    float randomX = nextFloat() * (Ai111RandomAimRangePx * 2f) -
                        Ai111RandomAimRangePx;
                    float randomY = nextFloat() * (Ai111RandomAimRangePx * 2f) -
                        Ai111RandomAimRangePx;
                    float shotX = dx + randomX;
                    float shotY = dy + randomY;
                    shotX *= 1f + nextInt(-Ai111SpreadHalfRange,
                        Ai111SpreadHalfRange + 1) * Ai111SpreadScale;
                    shotY *= 1f + nextInt(-Ai111SpreadHalfRange,
                        Ai111SpreadHalfRange + 1) * Ai111SpreadScale;
                    Ai111SafeNormalize(shotX, shotY, 0f, 1f,
                        out float snx, out float sny);
                    shotX = snx * Ai111ShotSpeedPx;
                    shotY = sny * Ai111ShotSpeedPx;
                    shotX *= 1f + nextInt(-Ai111SpreadHalfRange,
                        Ai111SpreadHalfRange + 1) / Ai111SecondSpreadDivisor;
                    shotY *= 1f + nextInt(-Ai111SpreadHalfRange,
                        Ai111SpreadHalfRange + 1) / Ai111SecondSpreadDivisor;
                    events.FireProjectile = true;
                    events.FireOriginXPx = aimCenterXPx;
                    events.FireOriginYPx = aimCenterYPx;
                    events.FireVelocityXPx = shotX;
                    events.FireVelocityYPx = shotY;
                }
            }
        }

        bool lift = false;
        if (ctx.TargetCenterYPx < state.CenterYPx)
            lift = true;
        if (!lift && ctx.CenterTileSolid)
            lift = true;
        if (lift)
        {
            state.VelocityYPx -= Ai111LiftAccelPx;
            if (state.VelocityYPx < Ai111LiftMinVYPx)
                state.VelocityYPx = Ai111LiftMinVYPx;
        }

        state.CenterXPx += state.VelocityXPx;
        state.CenterYPx += state.VelocityYPx;
        return state;
    }

    private Vector3 Ai111PixelToWorld(float xPx, float yPx) =>
        new(xPx * Ai111Pixel, -yPx * Ai111Pixel, _ai111AnchorZ);

    private int Ai111NextIntRuntime(int minInclusive, int maxExclusive) =>
        GD.RandRange(minInclusive, maxExclusive - 1);

    private float Ai111NextFloatRuntime() => (float)GD.Randf();

    private void TickAi111LightningBug(float dt)
    {
        if (!_ai111Active || IsDead || dt <= 0f) return;
        _ai111TickAccumulator += dt * 60f;
        int steps = (int)_ai111TickAccumulator;
        if (steps <= 0) return;
        _ai111TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi111RuntimeTick();
        }
    }

    private void StepAi111RuntimeTick()
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        var terrain = main?.Terrain;
        using var tool = terrain?.GetVoxelTool();
        int cellZ = 0;
        if (terrain != null)
            cellZ = Mathf.FloorToInt(terrain.ToLocal(GlobalPosition).Z);

        bool Solid(int tileX, int tileY)
        {
            if (tool == null) return false;
            return Blocks.IsFullSolidModel((int)tool.GetVoxel(
                new Vector3I(tileX, -tileY - 1, cellZ)));
        }

        float selfXPx = _ai111State.CenterXPx;
        float selfYPx = _ai111State.CenterYPx;
        Node3D? bestTarget = null;
        float bestTargetXPx = 0f;
        float bestTargetYPx = 0f;
        float bestDistSq = float.MaxValue;

        // TargetClosestOldOnesInvasion: OnlyCrystal NPC target first, then
        // players inside 200 px; nearest squared 2D pixel distance wins.
        foreach (Node node in GetTree().GetNodesInGroup("eternia_crystal"))
        {
            if (node is not Node3D crystal || !GodotObject.IsInstanceValid(crystal) ||
                crystal.IsQueuedForDeletion())
                continue;
            if (crystal is EterniaCrystal ec && ec.IsDead)
                continue;
            Vector3 centerWorld = crystal.GlobalPosition + Vector3.Up * 0.85f;
            float tx = centerWorld.X / Ai111Pixel;
            float ty = -centerWorld.Y / Ai111Pixel;
            float ddx = tx - selfXPx;
            float ddy = ty - selfYPx;
            float distSq = ddx * ddx + ddy * ddy;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestTarget = crystal;
                bestTargetXPx = tx;
                bestTargetYPx = ty;
            }
        }

        Player? player = Player;
        if (player != null && GodotObject.IsInstanceValid(player) &&
            !player.IsDead)
        {
            Vector3 centerWorld = player.GlobalPosition + Vector3.Up * 0.85f;
            float tx = centerWorld.X / Ai111Pixel;
            float ty = -centerWorld.Y / Ai111Pixel;
            float ddx = tx - selfXPx;
            float ddy = ty - selfYPx;
            float distSq = ddx * ddx + ddy * ddy;
            if (distSq <= Ai111FarRangePx * Ai111FarRangePx &&
                distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestTarget = player;
                bestTargetXPx = tx;
                bestTargetYPx = ty;
            }
        }

        bool hasTarget = bestTarget != null;
        bool canHit = false;
        if (hasTarget && bestTarget != null)
        {
            Vector3 selfWorld = Ai111PixelToWorld(selfXPx, selfYPx);
            Vector3 targetWorld = Ai111PixelToWorld(bestTargetXPx, bestTargetYPx);
            canHit = Ai111TerrainCanHit(tool, selfWorld, targetWorld);
        }

        int baseTileX = (int)selfXPx >> 4;
        int baseTileY = (int)selfYPx >> 4;
        bool centerTileSolid = Solid(baseTileX, baseTileY);

        _ai111Peers.Clear();
        if (GetTree() != null)
        {
            foreach (Node node in GetTree().GetNodesInGroup("dd2_enemy"))
            {
                if (node is not OldOnesArmyEnemy other || ReferenceEquals(other, this) ||
                    !GodotObject.IsInstanceValid(other) || other.IsQueuedForDeletion() ||
                    other.IsDead || other.NpcId != Ai111NpcId)
                    continue;
                if (other._ai111Active)
                    _ai111Peers.Add(new Vector2(other._ai111State.CenterXPx,
                        other._ai111State.CenterYPx));
                else
                    _ai111Peers.Add(new Vector2(other.GlobalPosition.X / Ai111Pixel,
                        -other.GlobalPosition.Y / Ai111Pixel));
            }
        }

        var ctx = new Ai111Context
        {
            HasTarget = hasTarget,
            TargetCenterXPx = hasTarget ? bestTargetXPx : 0f,
            TargetCenterYPx = hasTarget ? bestTargetYPx : 0f,
            CanHit = canHit,
            CenterTileSolid = centerTileSolid,
            SameTypePeerCentersPx = _ai111Peers,
        };
        _ai111State = StepAi111State(_ai111State, ctx, Ai111NextIntRuntime,
            Ai111NextFloatRuntime, _ai111Events);

        if (_ai111Events.SpawnSound)
        {
            Ai111SpawnSoundCount++;
            PlayProfileSound("spawn");
        }
        if (_ai111Events.FireProjectile)
            SpawnAi111Projectile(main);

        Ai111TicksProcessed++;
        GlobalPosition = Ai111PixelToWorld(
            _ai111State.CenterXPx, _ai111State.CenterYPx);
        Velocity = new Vector3(
            _ai111State.VelocityXPx * Ai111Pixel * 60f,
            -_ai111State.VelocityYPx * Ai111Pixel * 60f, 0f);
    }

    private static bool Ai111TerrainCanHit(VoxelTool? tool, Vector3 from, Vector3 to)
    {
        if (tool == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var hit = tool.Raycast(from, delta / dist, dist - 0.05f);
        return hit == null;
    }

    private void SpawnAi111Projectile(Main? main)
    {
        Ai111FireCount++;
        Ai111LastShotOriginXPx = _ai111Events.FireOriginXPx;
        Ai111LastShotOriginYPx = _ai111Events.FireOriginYPx;
        Ai111LastShotVelocityXPx = _ai111Events.FireVelocityXPx;
        Ai111LastShotVelocityYPx = _ai111Events.FireVelocityYPx;
        if (main == null || main.Network?.IsClient == true) return;
        int damage = ResolveAi111ProjectileDamage(main.WorldDifficulty);
        Ai111LastProjectileDamage = damage;
        Vector3 origin = Ai111PixelToWorld(
            _ai111Events.FireOriginXPx, _ai111Events.FireOriginYPx);
        Vector3 velocity = new(
            _ai111Events.FireVelocityXPx * Ai111Pixel * 60f,
            -_ai111Events.FireVelocityYPx * Ai111Pixel * 60f, 0f);
        var projectile = new BossHazardProjectile
        {
            Name = $"Dd2Enemy_Projectile_{Ai111ProjectileId}",
            Velocity = velocity,
            Damage = damage,
            Radius = Ai111ProjectileRadiusPx * Ai111Pixel,
            LifeSeconds = Ai111ProjectileLifeSeconds,
            TargetPlayer = Player,
            BannerSource = TypeId,
            BoltColor = FactionDustColor,
            SpriteName = "Projectile_682",
            SpriteFrames = 1,
            SpritePixelWorldSize = Ai111ProjectileSpritePixel,
            DisableTerrainCollision = false,
            HitBuffId = Ai111ProjectileHitBuff,
            HitBuffDurationSeconds = Ai111ProjectileHitBuffSeconds,
        };
        projectile.AddToGroup("dd2_projectile");
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        ProjectilesFired++;
        LastProjectileDamage = damage;
        LastAttackName = "LightningZap";
        AttacksPerformed++;
        AttackSoundCount++;
        Ai111ZapSoundCount++;
        // Projectile 682 plays DD2_LightningBugZap on its first tick at the projectile position.
    }

    public void PlaceAi111ForTest(Vector3 worldPos, int direction = 1,
        float vx = 0f, float vy = 0f, bool resetLocalAi0 = true,
        bool resetLocalAi1 = true)
    {
        if (!_ai111Active) return;
        _ai111AnchorZ = worldPos.Z;
        _ai111State = InitialAi111State(
            worldPos.X / Ai111Pixel, -worldPos.Y / Ai111Pixel, direction);
        _ai111State.VelocityXPx = vx;
        _ai111State.VelocityYPx = vy;
        if (!resetLocalAi0)
            _ai111State.LocalAi0 = 1f;
        if (!resetLocalAi1)
            _ai111State.LocalAi1 = Ai111SpawnFadeTicks;
        _ai111TickAccumulator = 0f;
        GlobalPosition = worldPos;
        Velocity = Vector3.Zero;
    }

    public void AdvanceAi111ForTest(int ticks)
    {
        if (!_ai111Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi111RuntimeTick();
        }
    }
}
