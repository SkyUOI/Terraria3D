using Godot;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 171/475/505/506 (aiStyle 35) Rope Coil thrown projectile:
/// initial speed 10 px/tick toward aim, gravity 0.2 px/tick^2 after 30 ticks,
/// horizontal drag 0.985/tick, fall cap 14 px/tick, 400-tick lifetime.
/// On terrain impact it unrolls up to 10 rope tiles downward from the projectile cell,
/// refunding leftover rope or the coil itself when nothing was placed.
/// </summary>
public partial class RopeCoilProjectile : Node3D
{
    public const string GroupName = "rope_coil_projectile";

    public string CoilItemId { get; set; } = string.Empty;
    public string RopeBlockId { get; set; } = string.Empty;
    public string RopeItemId { get; set; } = string.Empty;
    public Color VisualColor { get; set; } = new(0.61f, 0.48f, 0.24f);
    public Vector3 Velocity { get; set; }
    public Player? OwnerPlayer { get; set; }
    public float AgeTicks { get; private set; }
    public int PlacedCount { get; private set; }
    public bool ImpactResolved { get; private set; }

    public override void _Ready()
    {
        AddToGroup(GroupName);
        var mesh = new MeshInstance3D
        {
            Name = "CoilMesh",
            Mesh = new TorusMesh
            {
                InnerRadius = 0.07f,
                OuterRadius = 0.17f,
                Rings = 16,
                RingSegments = 8,
            },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = VisualColor,
                Roughness = 0.85f,
                Metallic = 0.05f,
            },
            Rotation = new Vector3(Mathf.Pi * 0.5f, 0f, 0f),
        };
        AddChild(mesh);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (ImpactResolved) return;
        float dt = (float)delta;
        if (dt <= 0f) return;
        AgeTicks += dt * RopeRules.TicksPerSecond;
        if (AgeTicks >= RopeRules.CoilLifetimeTicks)
        {
            ResolveFinish(0);
            return;
        }

        if (AgeTicks > RopeRules.CoilGravityDelayTicks)
        {
            float drag = Mathf.Pow(RopeRules.CoilHorizontalDragPerTick, dt * RopeRules.TicksPerSecond);
            float vy = Velocity.Y - RopeRules.CoilGravityWorld * dt;
            if (vy < -RopeRules.CoilMaxFallSpeedWorld) vy = -RopeRules.CoilMaxFallSpeedWorld;
            Velocity = new Vector3(Velocity.X * drag, vy, Velocity.Z * drag);
        }

        var main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        Vector3 move = Velocity * dt;
        if (move.LengthSquared() > 0.000001f && main?.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                Vector3 dir = move.Normalized();
                float reach = move.Length() + RopeRules.CoilRadiusWorld;
                var hit = tool.Raycast(GlobalPosition, dir, reach);
                if (hit != null)
                {
                    ResolveImpact(main, tool, hit);
                    return;
                }
            }
        }
        GlobalPosition += move;
        if (move.LengthSquared() > 0.000001f)
            RotateY(dt * 9f);
    }

    private void ResolveImpact(Main main, VoxelTool tool, VoxelRaycastResult hit)
    {
        Vector3 local = main.Terrain.ToLocal(GlobalPosition);
        Vector3I centerCell = (Vector3I)local.Floor();
        int centerModel = (int)tool.GetVoxel(centerCell);
        Vector3I startCell = centerCell;
        if (centerModel != 0 && !RopeRules.IsCellClimbable(tool, centerCell) &&
            !Blocks.IsCuttableModel(centerModel) &&
            !Blocks.IsPlatformModel(centerModel) && !Blocks.IsTrackModel(centerModel))
        {
            Vector3I previous = hit.PreviousPosition;
            int previousModel = (int)tool.GetVoxel(previous);
            if (previousModel == 0 || Blocks.IsCuttableModel(previousModel) ||
                RopeRules.IsCellClimbable(tool, previous))
                startCell = previous;
        }
        int placed = RopeRules.PlaceCoilColumn(main, tool, startCell, RopeBlockId,
            RopeRules.CoilPlacementCount);
        PlacedCount = placed;
        ResolveFinish(placed);
    }

    private void ResolveFinish(int placed)
    {
        if (ImpactResolved) return;
        ImpactResolved = true;
        PlacedCount = placed;
        var main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.SpawnManager != null)
        {
            if (placed <= 0 && !string.IsNullOrEmpty(CoilItemId))
                main.SpawnManager.SpawnDroppedItem(CoilItemId, 1, GlobalPosition);
            else if (placed > 0 && placed < RopeRules.CoilPlacementCount &&
                     !string.IsNullOrEmpty(RopeItemId))
                main.SpawnManager.SpawnDroppedItem(RopeItemId,
                    RopeRules.CoilPlacementCount - placed, GlobalPosition);
        }
        QueueFree();
    }
}
