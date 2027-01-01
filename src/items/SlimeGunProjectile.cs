using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Slime Gun Projectile 406 (aiStyle 60):
/// - Defaults: 14x14 hitbox, extraUpdates 2 (3 updates/tick), ignoreWater,
///   penetrate -1, alpha 255, invisible 1x1 sprite; ai[1] randomized 1.0..2.0.
/// - AI_060: scale -= 0.015 per update and splatters at scale <= 0 (40 dust 4).
///   ai[0] increments by 1 per update until it exceeds 3; then each update checks
///   a 14x14 rect against NPCs (not dontTakeDamage, lifeMax > 1) and other players,
///   applying Buff 137 Slimed for 180 ticks and killing on contact. After contact
///   checks ai[0] += ai[1]; once ai[0] > 30 gravity adds 0.1 px/update to Y.
///   Active updates emit six blue dust 4 puffs per update along velocity.
/// 3D mapping: the 2D screen velocity maps to the camera aim vector in 3D;
/// collision uses a physics sphere query matching the 14 px hitbox, and terrain
/// impact splatters via a voxel ray. Slimed is replicated on Entity as a cosmetic
/// blue slime-drip status with no damage/slowness, matching vanilla buff 137.
/// </summary>
public partial class SlimeGunProjectile : Node3D
{
    public const int VanillaProjectileId = 406;
    public const int ExtraUpdates = 2;
    public const float UpdatesPerTick = ExtraUpdates + 1;
    public const float PxWorld = 0.5f / 16f;
    public const float ScaleDecreasePerUpdate = 0.015f;
    public const float Ai0ContactThreshold = 3f;
    public const float Ai0GravityThreshold = 30f;
    public const float GravityPxPerUpdate = 0.1f;
    public const float SlimedSeconds = 180f / 60f;
    public const float CollisionRadius = 7f * PxWorld;

    public Player OwnerPlayer { get; set; } = null!;
    /// <summary>Vanilla velocity in pixels per projectile update (item shootSpeed 8).</summary>
    public Vector3 VelocityPxPerUpdate { get; set; }
    /// <summary>Vanilla ai[1] 1.0..2.0; values below 1 select a random roll on Ready.</summary>
    public float Ai1 { get; set; } = -1f;
    public float ScaleValue { get; private set; } = 1f;
    public float Ai0 { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public int TicksProcessed { get; private set; }
    public bool ContactEnabled { get; private set; }
    public bool HasAppliedSlimed { get; private set; }
    public int BuffedTargetsCount { get; private set; }
    public string LastBuffedTypeId { get; private set; } = string.Empty;
    public int DustBurstsSpawned { get; private set; }
    public int SplatterBurstsSpawned { get; private set; }
    public bool Finished { get; private set; }
    public float VelocityWorldPerSec => VelocityPxPerUpdate.Length() * UpdatesPerTick * PxWorld * 60f;

    private double _updateAccumulator;
    private readonly PhysicsShapeQueryParameters3D _shapeQuery = new() { CollisionMask = 1 };
    private readonly SphereShape3D _sphereShape = new() { Radius = CollisionRadius };
    private static readonly Color SlimeDustColor = new(0.05f, 0.35f, 1.0f, 0.85f);

    public override void _Ready()
    {
        AddToGroup("slime_gun_projectile");
        if (Ai1 < 1f) Ai1 = 1f + GD.Randf();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        TicksProcessed++;
        _updateAccumulator += delta * 60.0 * UpdatesPerTick;
        int updates = (int)_updateAccumulator;
        _updateAccumulator -= updates;
        if (updates <= 0) return;
        if (updates > 9) updates = 9;
        for (int i = 0; i < updates && !Finished; i++)
            StepUpdate();
    }

    public void StepUpdatesForTest(int count)
    {
        for (int i = 0; i < count && !Finished; i++)
            StepUpdate();
    }

    private void StepUpdate()
    {
        if (Finished) return;
        UpdatesProcessed++;
        ScaleValue -= ScaleDecreasePerUpdate;
        if (ScaleValue <= 0f)
        {
            Splatter(false);
            Finish();
            return;
        }
        if (Ai0 <= Ai0ContactThreshold)
        {
            Ai0 += 1f;
        }
        else
        {
            ContactEnabled = true;
            Ai0 += Mathf.Max(1f, Ai1);
            if (Ai0 > Ai0GravityThreshold)
                VelocityPxPerUpdate += Vector3.Down * GravityPxPerUpdate;
            SpawnTrailDust();
        }

        Vector3 move = VelocityPxPerUpdate * PxWorld;
        if (move.LengthSquared() > 1e-10f)
        {
            Vector3 previous = GlobalPosition;
            if (TryTerrainHit(previous, move))
            {
                Splatter(false);
                Finish();
                return;
            }
            GlobalPosition = previous + move;
        }

        if (Ai0 > Ai0ContactThreshold)
            TryApplySlimed();
    }

    private bool TryTerrainHit(Vector3 previous, Vector3 move)
    {
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        float distance = move.Length();
        Vector3 dir = move / distance;
        var hit = tool.Raycast(previous, dir, distance + CollisionRadius + 0.05f);
        if (hit == null) return false;
        GlobalPosition = previous + dir * Mathf.Max(0f, hit.Distance - CollisionRadius);
        return true;
    }

    private void TryApplySlimed()
    {
        if (HasAppliedSlimed || OwnerPlayer == null) return;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return;
        _shapeQuery.Shape = _sphereShape;
        _shapeQuery.Transform = new Transform3D(Basis.Identity, GlobalPosition);
        bool hitAny = false;
        foreach (var hit in space.IntersectShape(_shapeQuery))
        {
            var collider = hit["collider"].As<Node>();
            if (collider == null || collider == OwnerPlayer || collider is entities.npcs.Npc ||
                collider is not Entity victim || victim.IsDead ||
                victim.IsQueuedForDeletion())
                continue;
            // Vanilla skips dontTakeDamage NPCs and lifeMax <= 1; Slimed has no damage
            // or slow effect, only the cosmetic drippingSlime state.
            if (victim.Health == null || victim.Health.MaxHealth <= 1 || victim.DamageImmune)
                continue;
            victim.ApplyEntityDebuff("Slimed", SlimedSeconds);
            HasAppliedSlimed = true;
            BuffedTargetsCount++;
            LastBuffedTypeId = victim.TypeId;
            hitAny = true;
        }
        if (hitAny)
        {
            Splatter(true);
            Finish();
        }
    }

    private void SpawnTrailDust()
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        DustBurstsSpawned++;
        entities.bosses.DeerclopsDustBurst.Spawn(parent, GlobalPosition, 3, SlimeDustColor,
            1.15f, 0.32f, 0.35f, 0.055f, "slimegun_dust");
    }

    private void Splatter(bool onHit)
    {
        SplatterBurstsSpawned++;
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        entities.bosses.DeerclopsDustBurst.Spawn(parent, GlobalPosition, onHit ? 18 : 40,
            SlimeDustColor, 2.4f, 0.65f, 0.45f, 0.075f, "slimegun_splatter");
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        QueueFree();
    }
}
