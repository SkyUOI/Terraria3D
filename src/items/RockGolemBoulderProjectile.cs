using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 99 Boulder spawned by Rock Golem 631 death in For the
/// Worthy / getGoodWorld (NPC.cs 65191-65193). SetDefaults: 31x31 px,
/// aiStyle 25, friendly + hostile trap, penetrate -1, timeLeft 3600.
/// AI_025: gravity 0.3 px/tick^2 (max fall 16), floor bounce -0.2x only
/// above 5 px/tick, horizontal acceleration 0.05/tick up to 7 while falling
/// at <= 6 px/tick, side wall collision kills it. A stationary boulder picks
/// roll direction from nearby walls (1..3 tiles) or tile-X parity and starts
/// at 0.5 px/tick. 2D X maps to 3D world X; Z stays zero.
/// </summary>
public partial class RockGolemBoulderProjectile : Node3D
{
    public const int VanillaProjectileId = 99;
    public const float PixelWorldSize = 0.03125f;
    public const int BaseDamage = 70;
    public const float BaseKnockback = 10f;
    public const float LifetimeSeconds = 60f;
    public const float GravityPxPerTickSq = 0.3f;
    public const float MaxFallSpeedPx = 16f;
    public const float RollAccelerationPxPerTickSq = 0.05f;
    public const float InitialRollSpeedPx = 0.5f;
    public const float MaxRollSpeedPx = 7f;
    public const float RollAccelerationMaxFallPx = 6f;
    public const float BounceMinSpeedPx = 5f;
    public const float BounceDamping = 0.2f;
    public const float BoulderRadius = 31f * PixelWorldSize * 0.5f;
    public const int CountdownTicks = 3600;

    public Vector3 VelocityPxPerTick { get; set; }
    public int Damage { get; set; } = BaseDamage;
    public float Knockback { get; set; } = BaseKnockback;
    public Player? TargetPlayer { get; set; }
    public string BannerSource { get; set; } = string.Empty;
    public string SpriteName => "Projectile_99";
    public float LifeSeconds => LifetimeSeconds;
    public float TerrainBounceDamping => BounceDamping;
    public float TerrainBounceMinSpeedPx => BounceMinSpeedPx;
    public bool TerrainBounceStrictThreshold => true;
    public bool KillOnSideTerrainHit => true;
    public float HorizontalRollAccelerationPx => RollAccelerationPxPerTickSq;
    public float HorizontalRollMaxSpeedPx => MaxRollSpeedPx;
    public float CollisionRadius => BoulderRadius;
    public int TicksProcessed { get; private set; }
    public bool Finished { get; private set; }
    public Vector3 WorldVelocity =>
        VelocityPxPerTick * (PixelWorldSize * 60f);

    private float _accumulator;
    private bool _directionChosen;
    private int _rollDirection;
    private int _lastPlayerHitTick = -999;
    private readonly System.Collections.Generic.Dictionary<ulong, int>
        _lastEnemyHitTick = new();

    public static RockGolemBoulderProjectile? Spawn(Main? main,
        Player? target, Vector3 origin)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) ||
            !main.IsInsideTree())
            return null;
        var boulder = new RockGolemBoulderProjectile
        {
            Name = "RockGolemBoulder99",
            TargetPlayer = target,
            BannerSource = string.Empty,
        };
        main.AddChild(boulder);
        boulder.GlobalPosition = origin;
        return boulder;
    }

    public override void _Ready()
    {
        AddToGroup("rock_golem_boulder");
        AddToGroup("magic_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_99", 1);
        if (frames.Length > 0)
        {
            AddChild(new Hd2dSprite
            {
                Name = "BoulderSprite",
                SpriteName = "Projectile_99",
                TotalFrames = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 1f,
                PixelWorldSize = PixelWorldSize,
                BottomOffsetY = -frames[0].Height * PixelWorldSize * 0.5f,
                AlwaysAnimate = false,
            });
        }
        else
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh
                {
                    Radius = BoulderRadius,
                    Height = BoulderRadius * 2f,
                },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.62f, 0.60f, 0.56f),
                    Roughness = 0.85f,
                },
            });
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished || IsQueuedForDeletion()) return;
        float dt = (float)delta;
        if (dt <= 0f) return;
        _accumulator += dt * 60f;
        int steps = (int)_accumulator;
        if (steps <= 0) return;
        _accumulator -= steps;
        steps = Mathf.Min(steps, 10);
        for (int i = 0; i < steps; i++)
        {
            if (Finished || !GodotObject.IsInstanceValid(this) ||
                IsQueuedForDeletion())
                return;
            StepOneTick();
        }
    }

    private void EnsureRollDirection(Main main, VoxelTool tool)
    {
        if (_directionChosen && Mathf.Abs(VelocityPxPerTick.X) > 0.001f)
            return;
        Vector3 local = main.Terrain.ToLocal(GlobalPosition);
        int cellX = Mathf.FloorToInt(local.X);
        int cellY = Mathf.FloorToInt(local.Y);
        int cellZ = Mathf.FloorToInt(local.Z);
        bool Solid(int dx, int dy) => Blocks.IsSolidModel(
            (int)tool.GetVoxel(new Vector3I(cellX + dx, cellY + dy, cellZ)));
        int direction = 0;
        for (int distance = 1; distance <= 3 && direction == 0; distance++)
        {
            if (Solid(-distance, 0) || Solid(-distance, -1))
                direction = 1;
            else if (Solid(distance + 1, 0) || Solid(distance + 1, -1))
                direction = -1;
        }
        if (direction == 0)
            direction = ((cellX % 2) + 2) % 2 == 0 ? 1 : -1;
        _rollDirection = direction;
        _directionChosen = true;
        VelocityPxPerTick = new Vector3(
            direction * InitialRollSpeedPx, VelocityPxPerTick.Y, 0f);
    }

    private void StepOneTick()
    {
        if (Finished) return;
        TicksProcessed++;
        if (TicksProcessed >= CountdownTicks)
        {
            Finish();
            return;
        }
        var main = TargetPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null)
        {
            VelocityPxPerTick = new Vector3(
                VelocityPxPerTick.X,
                Mathf.Max(-MaxFallSpeedPx,
                    VelocityPxPerTick.Y - GravityPxPerTickSq),
                VelocityPxPerTick.Z);
            GlobalPosition += VelocityPxPerTick * PixelWorldSize;
            return;
        }
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null)
        {
            Finish();
            return;
        }
        EnsureRollDirection(main, tool);

        float fallPx = -VelocityPxPerTick.Y;
        if (HorizontalRollAccelerationPx > 0f &&
            Mathf.Abs(VelocityPxPerTick.X) > 0.001f &&
            fallPx <= RollAccelerationMaxFallPx)
        {
            float speed = Mathf.Min(MaxRollSpeedPx,
                Mathf.Abs(VelocityPxPerTick.X) +
                    RollAccelerationPxPerTickSq);
            VelocityPxPerTick = new Vector3(
                Mathf.Sign(VelocityPxPerTick.X) * speed,
                VelocityPxPerTick.Y, 0f);
        }
        VelocityPxPerTick = new Vector3(
            VelocityPxPerTick.X,
            Mathf.Max(-MaxFallSpeedPx,
                VelocityPxPerTick.Y - GravityPxPerTickSq), 0f);
        if (!MoveBoulder(main, tool))
            return;
        ApplyDamage(main);
    }

    private bool MoveBoulder(Main main, VoxelTool tool)
    {
        const float skin = 0.005f;
        float radius = CollisionRadius;
        // Vertical axis (floor bounce / ceiling stop).
        float dy = VelocityPxPerTick.Y * PixelWorldSize;
        if (Mathf.Abs(dy) > 0.000001f)
        {
            Vector3 dirY = dy < 0f ? Vector3.Down : Vector3.Up;
            float distY = Mathf.Abs(dy);
            var hitY = tool.Raycast(GlobalPosition, dirY,
                distY + radius + 0.05f);
            if (hitY != null)
            {
                Vector3 normal = hitY.Normal.LengthSquared() > 0.01f
                    ? hitY.Normal.Normalized()
                    : -dirY;
                bool yFace = Mathf.Abs(normal.Y) >= Mathf.Abs(normal.X) &&
                    Mathf.Abs(normal.Y) >= Mathf.Abs(normal.Z);
                if (yFace)
                {
                    float advance = Mathf.Clamp(
                        hitY.Distance - radius - skin, 0f, distY);
                    GlobalPosition += dirY * advance;
                    bool falling = VelocityPxPerTick.Y < 0f;
                    bool rebound = falling &&
                        Mathf.Abs(VelocityPxPerTick.Y) > BounceMinSpeedPx;
                    if (rebound)
                    {
                        VelocityPxPerTick = new Vector3(
                            VelocityPxPerTick.X,
                            -VelocityPxPerTick.Y * BounceDamping, 0f);
                    }
                    else
                    {
                        VelocityPxPerTick = new Vector3(
                            VelocityPxPerTick.X, 0f, 0f);
                    }
                }
                else
                {
                    GlobalPosition += new Vector3(0f, dy, 0f);
                }
            }
            else
            {
                GlobalPosition += new Vector3(0f, dy, 0f);
            }
        }
        // Horizontal axis: any side wall kills the boulder.
        Vector3 horizontal = new(VelocityPxPerTick.X, 0f, 0f);
        float hdist = horizontal.Length() * PixelWorldSize;
        if (hdist <= 0.000001f) return true;
        Vector3 hdir = horizontal.Normalized();
        var hitH = tool.Raycast(GlobalPosition, hdir, hdist + radius + 0.05f);
        if (hitH != null)
        {
            Vector3 normal = hitH.Normal.LengthSquared() > 0.01f
                ? hitH.Normal.Normalized()
                : -hdir;
            bool sideFace = Mathf.Abs(normal.Y) <
                Mathf.Max(Mathf.Abs(normal.X), Mathf.Abs(normal.Z));
            if (sideFace)
            {
                float advance = Mathf.Clamp(
                    hitH.Distance - radius - skin, 0f, hdist);
                GlobalPosition += hdir * advance;
                Finish();
                return false;
            }
        }
        GlobalPosition += hdir * hdist;
        return true;
    }

    private void ApplyDamage(Main main)
    {
        Vector3 dir = VelocityPxPerTick.LengthSquared() > 0.000001f
            ? VelocityPxPerTick.Normalized()
            : Vector3.Right;
        if (TargetPlayer != null &&
            GodotObject.IsInstanceValid(TargetPlayer) &&
            !TargetPlayer.IsDead &&
            TicksProcessed - _lastPlayerHitTick >= 40)
        {
            Vector3 center = TargetPlayer.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) <= CollisionRadius + 0.75f)
            {
                _lastPlayerHitTick = TicksProcessed;
                int damage = TargetPlayer.BannerDamage(
                    BannerSource, Damage, incoming: true);
                if (Damage > 0)
                    TargetPlayer.TakeDamage(damage, dir, Knockback,
                        DamageType.Contact);
            }
        }
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node is not Enemy enemy || enemy.IsDead ||
                enemy.IsQueuedForDeletion()) continue;
            ulong id = enemy.GetInstanceId();
            if (_lastEnemyHitTick.TryGetValue(id, out int last) &&
                TicksProcessed - last < 30)
                continue;
            if (enemy.GlobalPosition.DistanceTo(GlobalPosition) >
                CollisionRadius + 0.85f)
                continue;
            _lastEnemyHitTick[id] = TicksProcessed;
            enemy.ReceiveDamage(Damage, dir, Knockback, DamageType.Contact,
                playerAttack: false);
        }
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        if (main != null)
        {
            VanillaDustBurst.Spawn(main, GlobalPosition, 1, 10,
                0.8f, 0.5f, 0.4f, 0.75f, "rock_golem_boulder_dust");
        }
        SoundManager.PlayLegacyNamedCue("Dig_0");
        QueueFree();
    }

    public void AdvanceBoulderForTest(int ticks)
    {
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (Finished || !GodotObject.IsInstanceValid(this) ||
                IsQueuedForDeletion())
                return;
            StepOneTick();
        }
    }
}
