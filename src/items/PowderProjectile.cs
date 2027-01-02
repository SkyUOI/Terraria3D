using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 conversion powder projectiles:
/// - 10 Purification Powder (Item 66), WorldGen.Convert type 11 (size 1)
/// - 11 Vile Powder (Item 67), WorldGen.Convert type 1 Corruption
/// - 463 Vicious Powder (Item 2886), WorldGen.Convert type 4 Crimson
/// All are invisible 64x64 px hitbox AI style 6 projectiles: shootSpeed 4,
/// velocity *= 0.95/tick, killed at ai[0] == 180, no tile collision, ignoreWater.
/// The first tick spawns 30 dust particles (Dust ID 20 / 21 / 231). Every tick
/// converts overlapping tiles with WorldGen.Convert(x, y, type, size: 1), so the
/// 4x4 tile box plus the size-1 3x3 expansion is mapped here to a 7x7x7 voxel cube
/// around the projectile (larger on infected-seed Purification Powder, matching
/// the 64 -> 106 px width multiplier).
/// </summary>
public partial class PowderProjectile : Node3D
{
    public const float PixelWorld = 0.03125f;
    public const float VelocityScale = PixelWorld * 60f;
    public const float InitialSpeedPxPerTick = 4f;
    public const float DecayPerTick = 0.95f;
    public const int MaxAgeTicks = 180;
    public const int BaseBoxHalfExtentCells = 2;
    public const int ConversionSizeOneMargin = 1;
    public const int InfectedSeedExtraExtentCells = 2;
    public const int InitialDustCount = 30;

    public string SourceItemId { get; set; } = "PurificationPowder";
    public int ProjectileType { get; set; } = 10;
    public Vector3 VelocityPxPerTick => _velocityPx;
    public Vector3 VelocityWorld => _velocityPx * VelocityScale;
    public int AgeTicks { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int TouchedCells { get; private set; }
    public int ConvertedCells { get; private set; }
    public bool Finished { get; private set; }

    private Vector3 _velocityPx;
    private float _tickAccumulator;
    private bool _initialDustSpawned;
    private readonly HashSet<Vector3I> _visitedCells = [];

    public override void _Ready()
    {
        AddToGroup("powder_projectile");
        AddToGroup($"powder_projectile_{ProjectileType}");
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
        ConvertNearbyBlocks();
        GlobalPosition += _velocityPx * PixelWorld;
        if (AgeTicks >= MaxAgeTicks) Finish();
    }

    public int DustIdForProjectile() => ProjectileType switch
    {
        10 => 20,
        11 => 21,
        463 => 231,
        _ => -1,
    };

    private void SpawnInitialDust()
    {
        Node? parent = GetTree()?.CurrentScene ?? GetParent();
        int dustId = DustIdForProjectile();
        if (parent == null || dustId < 0) return;
        // Vanilla type == 463 overrides num50 to 231; otherwise DustID is 10 + type.
        VanillaDustBurst.Spawn(parent, GlobalPosition, dustId, InitialDustCount,
            speed: 1.3f, spread: 0.9f, duration: 0.7f, scale: 0.55f,
            group: "powder_dust", noGravity: false);
        DustBurstsSpawned++;
    }

    private void ConvertNearbyBlocks()
    {
        Main? main = GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return;
        int conversionType = ProjectileType switch
        {
            10 => WorldConvertRules.PowderPurification,
            11 => WorldConvertRules.Corruption,
            463 => WorldConvertRules.Crimson,
            _ => -1,
        };
        if (conversionType < 0) return;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return;
        Vector3 local = main.Terrain.ToLocal(GlobalPosition);
        Vector3I center = new(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        int extent = BaseBoxHalfExtentCells + ConversionSizeOneMargin;
        if (ProjectileType == 10 && WorldPlan.InfectedSeed)
            extent += InfectedSeedExtraExtentCells;
        for (int dx = -extent; dx <= extent; dx++)
        {
            for (int dy = -extent; dy <= extent; dy++)
            {
                for (int dz = -extent; dz <= extent; dz++)
                {
                    Vector3I cell = center + new Vector3I(dx, dy, dz);
                    if (_visitedCells.Contains(cell)) continue;
                    if (!tool.IsAreaEditable(new Aabb((Vector3)cell, Vector3.One))) continue;
                    _visitedCells.Add(cell);
                    TouchedCells++;
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    int next = WorldConvertRules.ConvertModel(model, conversionType);
                    if (next == model) continue;
                    tool.SetVoxel(cell, (ulong)next);
                    main.Persistence?.RecordVoxelEdit(cell, next);
                    main.Network?.NotifyLocalVoxelEdit(cell, next);
                    main.MossSystem?.NotifyBlockChanged(cell, next);
                    ConvertedCells++;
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
