using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 820 (Chum Bucket, aiStyle 163):
/// - Item 4608 throws at shootSpeed 7 px/tick with gravity +0.3 px/tick^2, 0.98 horizontal drag,
///   15.9 px/tick fall cap, tile collision and 86400-tick lifetime.
/// - In liquid it floats at the water surface with 0.9 horizontal drag; while floating in Water
///   it contributes chum to fishing (bobber pond count) and is consumed after 10 fishing checks
///   (vanilla ai[0] >= 10 stops adding chum locations and expires after 60 ticks).
/// </summary>
public partial class ChumBucketProjectile : Node3D
{
    public const string GroupName = "chum_bucket";
    public const int MaxFishingUses = 10;
    /// <summary>Terraria tile/pixel density: 16 px = 0.5 world units.</summary>
    public const float PixelWorldSize = 0.03125f;
    /// <summary>Vanilla Item 4608 shootSpeed 7 px/tick converted to world units/sec.</summary>
    public const float ShootSpeed = 7f * PixelWorldSize * 60f;
    /// <summary>Vanilla aiStyle 163 gravity 0.3 px/tick^2 converted to world units/sec^2.</summary>
    public const float Gravity = 0.3f * PixelWorldSize * 3600f;
    public const float MaxFallSpeed = 15.9f * PixelWorldSize * 60f;
    public const float LifetimeSeconds = 86400f / 60f;
    /// <summary>Vanilla floats with Center.Y = waterline; nudge slightly under bounds top so GetFluidAt stays wet.</summary>
    public const float WaterlineSink = 0.05f;

    public Vector3 Velocity { get; set; }
    public Player? OwnerPlayer { get; set; }
    public FluidType ActiveFluid { get; private set; } = FluidType.None;
    public bool InWater => ActiveFluid == FluidType.Water;
    public bool IsWet => ActiveFluid != FluidType.None;
    public bool HitTerrain { get; private set; }
    public int WaterSplashCount { get; private set; }
    public int FishingUsesConsumed { get; private set; }
    public int UsesRemaining { get; private set; } = MaxFishingUses;
    public bool ActiveForFishing => InWater && UsesRemaining > 0 && !IsQueuedForDeletion();
    public float Age { get; private set; }
    public float WaterSurfaceY => _waterSurfaceY;

    private float _waterSurfaceY;
    private bool _wasWet;

    public override void _Ready()
    {
        AddToGroup(GroupName);
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_820", 4, 1, 4);
        if (frames.Length > 0)
        {
            AddChild(new Hd2dSprite
            {
                Name = "ChumBucketSprite",
                SpriteName = "Projectile_820",
                TotalFrames = 4,
                SheetColumns = 1,
                SheetRows = 4,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 4,
                AnimationFps = 6f,
                PixelWorldSize = PixelWorldSize,
                BottomOffsetY = -frames[0].Height * PixelWorldSize * 0.5f,
                AlwaysAnimate = true,
            });
        }
        else
        {
            AddChild(new MeshInstance3D
            {
                Name = "ChumBucketFallback",
                Mesh = new BoxMesh { Size = new Vector3(0.38f, 0.42f, 0.38f) },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.55f, 0.34f, 0.20f),
                    Roughness = 0.8f,
                },
            });
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        Age += dt;
        if (Age >= LifetimeSeconds)
        {
            QueueFree();
            return;
        }

        var main = GetTree()?.CurrentScene as Main;
        var fluids = main?.FluidSystem;
        FluidType fluid = fluids?.GetFluidAt(GlobalPosition) ?? FluidType.None;
        ActiveFluid = fluid;
        if (fluid != FluidType.None)
        {
            if (!_wasWet)
            {
                _waterSurfaceY = FindFluidSurface(fluids!, fluid);
                WaterSplashCount++;
                SoundManager.PlaySplash(GlobalPosition);
            }
            _wasWet = true;
            // Vanilla wet branch: horizontal 0.9 drag, upward buoyancy capped at 8 px/tick,
            // settling on the waterline (base.Center.Y > waterLine check).
            float drag = Mathf.Pow(0.9f, dt * 60f);
            float targetY = _waterSurfaceY - WaterlineSink;
            float verticalError = targetY - GlobalPosition.Y;
            float vy = Mathf.Clamp(verticalError * 10f + Velocity.Y * 0.25f,
                -8f * PixelWorldSize * 60f, 8f * PixelWorldSize * 60f);
            if (Mathf.Abs(verticalError) < 0.03f) vy = 0f;
            Velocity = new Vector3(Velocity.X * drag, vy, Velocity.Z * drag);
            GlobalPosition += new Vector3(Velocity.X, 0f, Velocity.Z) * dt + Vector3.Up * vy * dt;
            return;
        }

        _wasWet = false;
        HitTerrain = false;
        float airDrag = Mathf.Pow(0.98f, dt * 60f);
        Velocity = new Vector3(
            Velocity.X * airDrag,
            Mathf.Max(Velocity.Y - Gravity * dt, -MaxFallSpeed),
            Velocity.Z * airDrag);
        Vector3 move = Velocity * dt;
        if (move.LengthSquared() > 0.000001f && main?.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                Vector3 dir = move.Normalized();
                var hit = tool.Raycast(GlobalPosition, dir, move.Length() + 0.05f);
                if (hit != null)
                {
                    GlobalPosition += dir * Mathf.Max(0f, hit.Distance - 0.02f);
                    Velocity = Vector3.Zero;
                    HitTerrain = true;
                    return;
                }
            }
        }
        GlobalPosition += move;
    }

    private float FindFluidSurface(FluidSystem fluids, FluidType fluid)
    {
        const float step = 0.1f;
        float y = GlobalPosition.Y;
        for (int i = 0; i < 64; i++)
        {
            y += step;
            if (fluids.GetFluidAt(new Vector3(GlobalPosition.X, y, GlobalPosition.Z)) != fluid)
                return y - step;
        }
        return GlobalPosition.Y + 1.0f;
    }

    /// <summary>Vanilla ReduceRemainingChumsInPool increments ai[0] per bobber check; expiry at 10.</summary>
    public bool ConsumeFishingUse()
    {
        if (UsesRemaining <= 0) return false;
        UsesRemaining--;
        FishingUsesConsumed++;
        if (UsesRemaining <= 0)
            QueueFree();
        return true;
    }
}
