using System;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 1019 Fertilizer and 1051 Super Fertilizer (Infused Fertilizer),
/// aiStyle 6: shootSpeed 3 px/tick, velocity *= 0.95 per tick, invisible projectile that
/// scans a 64x64 px (4x4 tile) box every tick and calls AttemptToGrowTreeFromSapling with
/// ignoreWalls=true; Super Fertilizer adds treeHeightAddon 15. Dies when velocity &lt; 0.5
/// px/tick or ai[0] reaches 180. Spawns 40 dirt dust particles (1019) or 50 with 1/3 extra
/// shimmer-gold particles (1051).
/// </summary>
public partial class FertilizerProjectile : Node3D
{
    public const float PixelWorld = 0.03125f;
    public const float VelocityScale = PixelWorld * 60f;
    public const float InitialSpeedPxPerTick = 3f;
    public const float DecayPerTick = 0.95f;
    public const float KillSpeedPxPerTick = 0.5f;
    public const int MaxAgeTicks = 180;
    public const int ScanHalfExtentCells = 2;
    public const int RegularDustCount = 40;
    public const int SuperDustCount = 50;
    public const int SuperTreeHeightAddon = 15;

    public string SourceItemId { get; set; } = "Fertilizer";
    public bool IsSuperFertilizer { get; set; }
    public int ProjectileType => IsSuperFertilizer ? 1051 : 1019;
    public int TreeHeightAddon => IsSuperFertilizer ? SuperTreeHeightAddon : 0;
    public Vector3 VelocityPxPerTick => _velocityPx;
    public Vector3 VelocityWorld => _velocityPx * VelocityScale;
    public int AgeTicks { get; private set; }
    public int GrownSaplings { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int GrowthDustBurstsSpawned { get; private set; }
    public bool Finished { get; private set; }

    private Vector3 _velocityPx;
    private float _tickAccumulator;
    private bool _initialDustSpawned;

    public override void _Ready()
    {
        AddToGroup("fertilizer_projectile");
        AddToGroup($"fertilizer_projectile_{ProjectileType}");
    }

    public void Launch(Vector3 initialVelocityWorldPerSecond)
    {
        _velocityPx = initialVelocityWorldPerSecond / VelocityScale;
    }

    public void AdvanceForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        float dt = Mathf.Clamp((float)delta, 0f, 0.05f);
        if (dt <= 0f) return;
        _tickAccumulator += dt * 60f;
        while (_tickAccumulator >= 1f && !Finished)
        {
            _tickAccumulator -= 1f;
            StepTick();
        }
    }

    private void StepTick()
    {
        if (Finished) return;
        if (!_initialDustSpawned)
        {
            _initialDustSpawned = true;
            SpawnInitialDust();
        }
        _velocityPx *= DecayPerTick;
        AgeTicks++;
        GrowNearbySaplings();
        GlobalPosition += _velocityPx * PixelWorld;
        if (AgeTicks >= MaxAgeTicks || _velocityPx.Length() < KillSpeedPxPerTick)
            Finish();
    }

    private void SpawnInitialDust()
    {
        Node? parent = GetTree()?.CurrentScene ?? GetParent();
        if (parent == null) return;
        Color dirt = new(0.62f, 0.43f, 0.25f);
        if (IsSuperFertilizer)
        {
            // Vanilla type 1051: 50 dust, each 1/3 ShimmerSpark (309) else Dirt (0).
            int golden = SuperDustCount / 3;
            int brown = SuperDustCount - golden;
            DeerclopsDustBurst.Spawn(parent, GlobalPosition, brown, dirt,
                2.0f, 0.9f, 0.55f, 0.11f, "fertilizer_dust");
            DeerclopsDustBurst.Spawn(parent, GlobalPosition, golden,
                new Color(0.95f, 0.80f, 0.32f), 2.2f, 0.85f, 0.55f, 0.10f, "fertilizer_dust");
            DustBurstsSpawned += 2;
        }
        else
        {
            DeerclopsDustBurst.Spawn(parent, GlobalPosition, RegularDustCount, dirt,
                2.0f, 0.9f, 0.55f, 0.11f, "fertilizer_dust");
            DustBurstsSpawned += 1;
        }
    }

    private void GrowNearbySaplings()
    {
        Main? main = GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null || main.Trees == null) return;
        if (main.Network is { IsClient: true }) return;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return;
        Vector3 local = main.Terrain.ToLocal(GlobalPosition);
        Vector3I center = new(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        for (int dx = -ScanHalfExtentCells; dx <= ScanHalfExtentCells; dx++)
        {
            for (int dy = -ScanHalfExtentCells; dy <= ScanHalfExtentCells; dy++)
            {
                for (int dz = -ScanHalfExtentCells; dz <= ScanHalfExtentCells; dz++)
                {
                    var cell = center + new Vector3I(dx, dy, dz);
                    int model = (int)tool.GetVoxel(cell);
                    if (!Blocks.IsSaplingModel(model)) continue;
                    if (!main.Trees.TryInstantGrowSapling(tool, cell, TreeHeightAddon, ignoreWalls: true))
                        continue;
                    GrownSaplings++;
                    int height = main.Trees.LastGrownHeight;
                    Vector3 canopy = main.Terrain.ToGlobal((Vector3)cell +
                        new Vector3(0.5f, Mathf.Max(2, height * 0.65f), 0.5f));
                    DeerclopsDustBurst.Spawn(main, canopy, 16,
                        new Color(0.42f, 0.78f, 0.34f), 1.3f, 1.0f, 0.65f, 0.10f,
                        "fertilizer_leaf_dust");
                    GrowthDustBurstsSpawned++;
                }
            }
        }
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        SetPhysicsProcess(false);
        SetProcess(false);
        QueueFree();
    }
}
