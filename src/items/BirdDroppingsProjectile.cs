using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla hostile Projectile 1080 Bird Droppings spawned by AI_024
/// BirdThatCanPoop critters (NPCID.Sets 442 and 671..675). SetDefaults:
/// 10x10, aiStyle 200, alpha 255, penetrate -1, ignoreWater, no damage,
/// default timeLeft 3600, tileCollide true. AI_200: gravity +0.3 px/tick^2
/// down (screen Y) capped at 16, emits Dust 329, kills on overlapping any
/// active player or tile collision. Kill applies BuffID 120 Stinky for 600
/// ticks when its 10x10 rect overlaps a living player, plays SoundID.Item177
/// and emits 30 Dust 329. 2D X maps to world X, screen Y down to -world Y.
/// </summary>
public partial class BirdDroppingsProjectile : Node3D
{
    public const int VanillaProjectileId = 1080;
    public const float PixelWorldSize = 0.03125f;
    public const float GravityPxPerTickSq = 0.3f;
    public const float MaxFallSpeedPx = 16f;
    public const int InitialTimeLeftTicks = 3600;
    public const float WidthPx = 10f;
    public const float HeightPx = 10f;
    public const int StinkyBuffDurationTicks = 600;
    public const string StinkyBuffId = "Stinky";
    public const string KillSoundName = "Item_177";
    public const int KillDustId = 329;
    public const int KillDustCount = 30;

    public struct State
    {
        public float CenterXPx;
        public float CenterYPx; // screen Y down
        public float VelocityXPx;
        public float VelocityYPx;
        public int TimeLeftTicks;
        public int TicksProcessed;
        public bool Finished;
        public bool StinkyApplied;
    }

    public State ProjectileState { get; private set; }
    public Vector3 VelocityPxPerTick =>
        new(ProjectileState.VelocityXPx, -ProjectileState.VelocityYPx, 0f);
    public int TimeLeftTicks => ProjectileState.TimeLeftTicks;
    public int TicksProcessed => ProjectileState.TicksProcessed;
    public bool Finished => ProjectileState.Finished;
    public Player? TargetPlayer { get; set; }
    public bool StinkyApplied => ProjectileState.StinkyApplied;
    public string SpriteName => "Projectile_1080";
    public float Radius => WidthPx * 0.5f * PixelWorldSize;

    private float _accumulator;

    public static State InitialState(float centerXPx, float centerYPx) => new()
    {
        CenterXPx = centerXPx,
        CenterYPx = centerYPx,
        VelocityXPx = 0f,
        VelocityYPx = 0f,
        TimeLeftTicks = InitialTimeLeftTicks,
    };

    /// <summary>Pure AI_200 + projectile lifetime step.</summary>
    public static State StepState(State state, bool terrainCollision,
        bool overlapsLivingPlayer)
    {
        if (state.Finished) return state;
        state.TicksProcessed++;
        state.TimeLeftTicks--;
        if (state.TimeLeftTicks <= 0)
        {
            state.Finished = true;
            state.StinkyApplied = overlapsLivingPlayer;
            return state;
        }
        state.VelocityYPx += GravityPxPerTickSq;
        if (state.VelocityYPx > MaxFallSpeedPx)
            state.VelocityYPx = MaxFallSpeedPx;
        state.CenterXPx += state.VelocityXPx;
        state.CenterYPx += state.VelocityYPx;
        if (terrainCollision || overlapsLivingPlayer)
        {
            state.Finished = true;
            state.StinkyApplied = overlapsLivingPlayer;
        }
        return state;
    }

    public static bool DroppingOverlapsPlayer(float centerXPx, float centerYPx,
        float playerCenterXPx, float playerCenterYPx)
    {
        float left = centerXPx - WidthPx * 0.5f;
        float right = centerXPx + WidthPx * 0.5f;
        float top = centerYPx - HeightPx * 0.5f;
        float bottom = centerYPx + HeightPx * 0.5f;
        float pLeft = playerCenterXPx - 10f;
        float pRight = playerCenterXPx + 10f;
        float pTop = playerCenterYPx - 21f;
        float pBottom = playerCenterYPx + 21f;
        return left < pRight && right > pLeft && top < pBottom && bottom > pTop;
    }

    public static BirdDroppingsProjectile? Spawn(Main? main, Player? target,
        Vector3 originWorld)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) ||
            !main.IsInsideTree())
            return null;
        var dropping = new BirdDroppingsProjectile
        {
            Name = "BirdDroppings1080",
            TargetPlayer = target ?? main.Player,
            ProjectileState = InitialState(
                originWorld.X / PixelWorldSize,
                -originWorld.Y / PixelWorldSize),
        };
        main.AddChild(dropping);
        dropping.GlobalPosition = originWorld;
        return dropping;
    }

    public override void _Ready()
    {
        AddToGroup("bird_droppings_projectile");
        AddToGroup("boss_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_1080", 1);
        if (frames.Length > 0)
        {
            var sprite = new Hd2dSprite
            {
                Name = "DroppingsSprite",
                SpriteName = "Projectile_1080",
                TotalFrames = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 1f,
                PixelWorldSize = PixelWorldSize,
                BottomOffsetY = -frames[0].Height * PixelWorldSize * 0.5f,
                AlwaysAnimate = false,
            };
            // Vanilla SetDefaults alpha = 255; 3D Hd2dSprite has no alpha input,
            // so the cropped 8x8 sprite remains visible as a small dark dropping.
            AddChild(sprite);
        }
        else
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh
                {
                    Radius = Radius,
                    Height = Radius * 2f,
                },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.38f, 0.28f, 0.20f),
                    Roughness = 0.9f,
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
        int steps = Mathf.Min(10, (int)_accumulator);
        if (steps <= 0) return;
        _accumulator -= steps;
        for (int i = 0; i < steps && !Finished; i++)
            StepOneTick();
    }

    private void StepOneTick()
    {
        if (Finished) return;
        var main = TargetPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        // Physics step: temporary advance of pure state one tick to determine
        // movement, then terrain/player collision at the moved position.
        var before = ProjectileState;
        var moved = before;
        moved.TicksProcessed++;
        moved.TimeLeftTicks--;
        if (moved.TimeLeftTicks <= 0)
        {
            Vector3 expiredPos = new(
                moved.CenterXPx * PixelWorldSize,
                -moved.CenterYPx * PixelWorldSize,
                GlobalPosition.Z);
            // Kill() still applies Stinky when the expiring 10x10 rect overlaps.
            bool expiredOverlap = DroppingOverlapsTarget(moved, expiredPos);
            ProjectileState = moved;
            GlobalPosition = expiredPos;
            FinishAt(expiredPos, main, expiredOverlap);
            return;
        }
        moved.VelocityYPx += GravityPxPerTickSq;
        if (moved.VelocityYPx > MaxFallSpeedPx)
            moved.VelocityYPx = MaxFallSpeedPx;
        moved.CenterXPx += moved.VelocityXPx;
        moved.CenterYPx += moved.VelocityYPx;
        Vector3 worldPos = new(
            moved.CenterXPx * PixelWorldSize,
            -moved.CenterYPx * PixelWorldSize,
            GlobalPosition.Z);
        bool terrainHit = DroppingHitsTerrain(main, worldPos);
        bool overlap = DroppingOverlapsTarget(moved, worldPos);
        ProjectileState = moved;
        GlobalPosition = worldPos;
        if (terrainHit || overlap)
        {
            FinishAt(worldPos, main, overlap);
            return;
        }
    }

    private bool DroppingOverlapsTarget(State state, Vector3 worldPos)
    {
        var target = TargetPlayer;
        if (target == null || !GodotObject.IsInstanceValid(target) ||
            target.IsDead) return false;
        float px = PixelWorldSize;
        float pcx = target.GlobalPosition.X / px;
        float pcy = -target.GlobalPosition.Y / px;
        return DroppingOverlapsPlayer(state.CenterXPx, state.CenterYPx, pcx, pcy);
    }

    private static bool DroppingHitsTerrain(Main? main, Vector3 worldPos)
    {
        if (main?.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(worldPos);
        float half = WidthPx * 0.5f / 16f;
        int minX = Mathf.FloorToInt(local.X - half + 0.0001f);
        int maxX = Mathf.FloorToInt(local.X + half - 0.0001f);
        int minY = Mathf.FloorToInt(local.Y - half + 0.0001f);
        int maxY = Mathf.FloorToInt(local.Y + half - 0.0001f);
        int minZ = Mathf.FloorToInt(local.Z - half + 0.0001f);
        int maxZ = Mathf.FloorToInt(local.Z + half - 0.0001f);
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

    private void FinishAt(Vector3 worldPos, Main? main, bool overlapsPlayer)
    {
        if (ProjectileState.Finished) return;
        var state = ProjectileState;
        state.Finished = true;
        state.StinkyApplied = overlapsPlayer;
        ProjectileState = state;
        if (overlapsPlayer)
        {
            var target = TargetPlayer;
            if (target != null && GodotObject.IsInstanceValid(target) &&
                !target.IsDead)
            {
                target.ApplyBuff(StinkyBuffId,
                    StinkyBuffDurationTicks / 60f);
            }
        }
        if (main != null)
        {
            VanillaDustBurst.Spawn(main, worldPos, KillDustId,
                KillDustCount, 0.8f, 0.5f, 0.4f, 0.7f,
                "bird_droppings_dust");
        }
        SoundManager.PlayLegacyNamedCue(KillSoundName);
        QueueFree();
    }

    public void AdvanceForTest(int ticks)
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
