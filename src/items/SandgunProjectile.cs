using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Sandgun projectiles 42/65/68/354 (aiStyle10):
/// straight flight until 60 updates, then +0.2 px/update^2 gravity capped at 10 px/update,
/// extraUpdates=1; tile collision kills and WorldGen.PlaceTile places Sand/Ebonsand/Pearlsand/Crimsand.
/// </summary>
public partial class SandgunProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "Sandgun";
    public string AmmoItemId { get; set; } = "SandBlock";
    public string BlockId { get; set; } = "Sand";
    public int ProjectileId { get; set; }
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public int ArmorPenetration { get; set; }
    public DamageType Kind { get; set; } = DamageType.Ranged;
    public float Knockback { get; set; } = 5f;
    public Vector3 Velocity { get; set; }
    public int RemainingUpdates { get; set; } = SandgunCatalog.SandgunTimeLeftUpdates;
    public int TimeLeftUpdates { get; set; } = SandgunCatalog.SandgunTimeLeftUpdates;
    public int UpdateAge { get; private set; }
    public float AgeSeconds { get; private set; }
    public bool Finished => _finished;
    public bool HasImpacted { get; private set; }
    public int PlacedBlockCount { get; private set; }
    public Vector3I PlacedBlockCell { get; private set; }
    public int DirectHitCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public int PierceRemaining { get; set; }
    public int ExtraUpdates => SandgunCatalog.SandgunExtraUpdates;
    public int MaxUpdates => SandgunCatalog.SandgunMaxUpdates;
    public int GravityDelayUpdates => SandgunCatalog.SandgunGravityDelayUpdates;
    public float GravityPxPerUpdateSquared => SandgunCatalog.SandgunGravityPxPerUpdateSquared;
    public float LifeSeconds => TimeLeftUpdates / (MaxUpdates * SandgunCatalog.TicksPerSecond);
    public string SpriteName { get; private set; } = "";
    public int SpriteFrames => 1;
    public float ExplosionRadius => 0f;

    private readonly List<Entity> _hostileBuffer = new();
    private readonly HashSet<ulong> _hitIds = new();
    private Hd2dSprite? _sprite;
    private float _fadeTimer;
    private float _ai1;
    private bool _finished;

    public static SandgunProjectile Create(SandgunAmmoInfo ammo, Player? owner, string sourceItemId,
        int damage, float knockback, Vector3 velocity, int critChance, int armorPenetration)
    {
        var spec = SandgunCatalog.GetSandProjectileSpec(ammo.ProjectileId);
        return new SandgunProjectile
        {
            OwnerPlayer = owner,
            SourceItemId = sourceItemId,
            AmmoItemId = ammo.ItemId,
            BlockId = ammo.BlockId,
            ProjectileId = ammo.ProjectileId,
            Damage = damage,
            CritChance = critChance,
            ArmorPenetration = armorPenetration,
            Knockback = knockback,
            Velocity = velocity,
            RemainingUpdates = SandgunCatalog.SandgunTimeLeftUpdates,
            TimeLeftUpdates = SandgunCatalog.SandgunTimeLeftUpdates,
            PierceRemaining = spec.Penetrate,
            SpriteName = spec.SpriteName,
        };
    }

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("sandgun_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, 1);
        if (frames.Length > 0)
        {
            float pixel = SandgunCatalog.SandgunSpritePixelWorldSize;
            _sprite = new Hd2dSprite
            {
                Name = "SandgunSprite",
                SpriteName = SpriteName,
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = pixel,
                BottomOffsetY = -frames[0].Height * pixel * 0.5f,
            };
            AddChild(_sprite);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (_finished)
        {
            _fadeTimer -= dt;
            if (_fadeTimer <= 0f) QueueFree();
            return;
        }
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        int substeps = MaxUpdates;
        float subDt = dt / substeps;
        for (int i = 0; i < substeps && !_finished; i++)
        {
            AgeSeconds += subDt;
            UpdateAge++;
            RemainingUpdates--;
            if (RemainingUpdates <= 0)
            {
                OnDeathAt(GlobalPosition);
                break;
            }
            TickMovementState();
            StepSubUpdate(subDt);
        }
    }

    private void TickMovementState()
    {
        _ai1 += 1f;
        float maxDownPx = SandgunCatalog.SandgunMaxDownSpeedPxPerTick;
        if (_ai1 >= SandgunCatalog.SandgunGravityDelayUpdates)
        {
            _ai1 = SandgunCatalog.SandgunGravityDelayUpdates;
            float factor = SandgunCatalog.PxPerUpdateToWorldPerSec(
                SandgunCatalog.SandgunExtraUpdates);
            Velocity += Vector3.Down *
                (SandgunCatalog.SandgunGravityPxPerUpdateSquared * factor);
        }
        float maxDownWorld = maxDownPx *
            SandgunCatalog.PxPerUpdateToWorldPerSec(SandgunCatalog.SandgunExtraUpdates);
        if (Velocity.Y < -maxDownWorld)
            Velocity = new Vector3(Velocity.X, -maxDownWorld, Velocity.Z);
    }

    private void StepSubUpdate(float subDt)
    {
        FillHostiles();
        Vector3 prev = GlobalPosition;
        Vector3 step = Velocity * subDt;
        Vector3 next = prev + step;
        float stepLen = step.Length();
        bool terrainHit = false;
        Vector3 terrainPoint = next;
        Vector3I terrainCell = default;
        Vector3I terrainPreviousCell = default;
        if (stepLen > 0.0001f && OwnerPlayer?.MainScene?.Terrain != null)
        {
            using var tool = OwnerPlayer.MainScene.Terrain.GetVoxelTool();
            if (tool != null)
            {
                var hit = tool.Raycast(prev, step / stepLen, stepLen + 0.05f);
                if (hit != null)
                {
                    terrainHit = true;
                    terrainPoint = prev + step / stepLen * Mathf.Max(0f, hit.Distance);
                    terrainCell = hit.Position;
                    terrainPreviousCell = hit.PreviousPosition;
                }
            }
        }
        Vector3 checkPoint = terrainHit ? terrainPoint : next;
        Entity? hitEnemy = FindHostileAt(checkPoint);
        if (hitEnemy != null)
        {
            GlobalPosition = checkPoint;
            HandleEnemyHit(hitEnemy);
            return;
        }
        if (terrainHit)
        {
            GlobalPosition = terrainPoint;
            HasImpacted = true;
            Vector3I placedCell = default;
            bool placed = OwnerPlayer != null && OwnerPlayer.TryPlaceSandgunBlockAtCell(
                terrainPreviousCell, BlockId, out placedCell);
            if (placed)
            {
                PlacedBlockCount++;
                PlacedBlockCell = placedCell;
            }
            _ = terrainCell;
            SpawnImpactDust(terrainPoint);
            Finish();
            return;
        }
        GlobalPosition = next;
    }

    private void FillHostiles()
    {
        _hostileBuffer.Clear();
        if (OwnerPlayer == null) return;
        foreach (var hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
            _hostileBuffer.Add(hostile);
    }

    private Entity? FindHostileAt(Vector3 point)
    {
        float hitRange = SandgunCatalog.SandgunCollisionRadius + 0.6f;
        foreach (var candidate in _hostileBuffer)
        {
            if (candidate == null || !GodotObject.IsInstanceValid(candidate) ||
                candidate.IsDead || candidate.IsQueuedForDeletion())
                continue;
            if (_hitIds.Contains(candidate.GetInstanceId())) continue;
            Vector3 center = candidate.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(point) <= hitRange)
                return candidate;
        }
        return null;
    }

    private void HandleEnemyHit(Entity target)
    {
        if (!_hitIds.Add(target.GetInstanceId())) return;
        Vector3 dir = Velocity.LengthSquared() > 0.0001f ? Velocity.Normalized() : Vector3.Forward;
        int before = target.Health?.CurrentHealth ?? 0;
        target.ReceiveDamage(Damage, dir, Knockback, Kind, playerAttack: true,
            respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
            armorPenetration: ArmorPenetration);
        int after = target.Health?.CurrentHealth ?? 0;
        if (after < before)
        {
            DirectHitCount++;
            LastHitDamage = before - after;
        }
        if (PierceRemaining == -1) return;
        PierceRemaining--;
        if (PierceRemaining <= 0)
            OnDeathAt(GlobalPosition);
    }

    private void OnDeathAt(Vector3 worldPosition)
    {
        if (_finished) return;
        HasImpacted = true;
        TryPlaceAtWorldPosition(worldPosition, out bool placed, out Vector3I placedCell);
        if (placed)
        {
            PlacedBlockCount++;
            PlacedBlockCell = placedCell;
        }
        SpawnImpactDust(worldPosition);
        Finish();
    }

    private void TryPlaceAtWorldPosition(Vector3 worldPosition, out bool placed,
        out Vector3I placedCell)
    {
        placed = false;
        placedCell = default;
        if (OwnerPlayer == null) return;
        placed = OwnerPlayer.TryPlaceSandgunBlockAtWorldPosition(worldPosition, BlockId,
            out placedCell);
    }

    private void SpawnImpactDust(Vector3 worldPosition)
    {
        var parent = OwnerPlayer?.MainScene ?? GetParent();
        if (parent == null) return;
        var spec = SandgunCatalog.GetSandProjectileSpec(ProjectileId);
        VanillaDustBurst.Spawn(parent, worldPosition, spec.DustId, 5, 1.4f, 0.35f, 0.35f,
            0.7f, "vanilla_dust");
    }

    /// <summary>Force the vanilla tile-collision impact at the current position (test helper).</summary>
    public void ForceImpactForTest()
    {
        if (_finished) return;
        OnDeathAt(GlobalPosition);
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        if (_sprite != null) _sprite.Visible = false;
        _fadeTimer = 0.15f;
    }
}
