using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 261 (Staff of Earth boulder), aiStyle 14:
/// - Item 1296 StaffofEarth: mana 18, damage 125, crit +20, useTime/useAnimation 24,
///   shootSpeed 12, shoot 261, knockBack 7.5, noMelee, magic, UseSound Item69.
/// - SetDefaults: width 32, height 34 (26x26 collision core), friendly, penetrate 6,
///   magic, ignoreWater, extraUpdates 1 (two updates per 60 Hz tick), timeLeft 3600.
/// - AI_014: localAI1 starts 1, localAI0 starts 80. rotation += velocity.X * 0.05,
///   plus spriteDirection * 0.01 while moving vertically. ai[0] increments each update;
///   once ai[0] > 15 it clamps to 15, applies 0.97 ground friction while velocity.Y == 0
///   and kills at |velocity.X| &lt;= 0.01, then adds 0.2 px/update^2 gravity.
/// - Tile collision aiStyle 14: horizontal axis reflects with -0.5x; downward Y reflects
///   with -0.5x only when the previous downward speed exceeds 1 px/update (otherwise it
///   rests at 0). A collision whose pre-hit axis speed exceeds 3 px/update triggers
///   HitTiles + Dig sound + MakeBoulderOfEarthExplosion dust/gore visuals (vanilla
///   CreateGroundExplosion is effect-only and does not remove tiles).
/// - Damage: no damage at all while speed &lt; 1.5 px/update; damage and knockback are
///   halved while speed &lt; 3.5 px/update (Projectile.cs Damage_PVE).
/// 3D mapping: 2D X maps to horizontal XZ vector components, 2D Y maps to world Y (gravity
/// is -Y); axis-separated voxel raycasts approximate the 26x26 swept square; the vanilla
/// sprite is a fixed-Y HD2D billboard and 2D rotation is tracked in RotationRadians state.
/// </summary>
public partial class StaffOfEarthBoulderProjectile : Node3D
{
    public const int VanillaProjectileId = 261;
    public const float ClassicPxWorld = 0.5f / 16f;
    public const int WidthPx = 32;
    public const int HeightPx = 34;
    public const int CollisionWidthPx = 26;
    public const int CollisionHeightPx = 26;
    public const int DefaultPierce = 6;
    public const int DefaultExtraUpdates = 1;
    public const int DefaultTimeLeftUpdates = 3600;
    public const float ShootSpeedPxPerUpdate = 12f;
    public const float GravityPxPerUpdate = 0.2f;
    public const int GravityStartAi0 = 15;
    public const float GroundFrictionPerUpdate = 0.97f;
    public const float GroundKillSpeedPx = 0.01f;
    public const float NoDamageSpeedPx = 1.5f;
    public const float HalfDamageSpeedPx = 3.5f;
    public const float BounceDamping = 0.5f;
    public const float ExplosionSpeedThresholdPx = 3f;
    public const int ExplosionDustTimerUpdates = 40;
    public const string ExplosionSoundName = "Dig_0";
    public const string DeathSoundName = "Dig_0";

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 125;
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public float Knockback { get; set; } = 7.5f;
    public int ArmorPenetration { get; set; }
    public Vector3 InitialDirection { get; set; } = Vector3.Forward;
    public float InitialSpeedPxPerUpdate { get; set; } = ShootSpeedPxPerUpdate;
    public int PierceRemaining { get; set; } = DefaultPierce;
    public int TimeLeftUpdates { get; set; } = DefaultTimeLeftUpdates;

    public int ProjectileId => VanillaProjectileId;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public int UpdatesRemaining { get; private set; } = DefaultTimeLeftUpdates;
    public int Ai0 => _ai0;
    public int LocalAi0 => _localAi0;
    public int LocalAi1 => _localAi1;
    public float RotationRadians => _rotationRadians;
    public float SpriteDirection => _spriteDirection;
    public float CurrentSpeedPxPerUpdate => _velocityPxPerUpdate.Length();
    public Vector3 VelocityPxPerUpdate => _velocityPxPerUpdate;
    public int GravityUpdatesApplied { get; private set; }
    public int GroundFrictionUpdates { get; private set; }
    public int BounceCount { get; private set; }
    public int ExplosionCount { get; private set; }
    public int LastExplosionVelocityTier { get; private set; }
    public int HitsRegistered { get; private set; }
    public int LastEffectiveDamage { get; private set; }
    public float LastEffectiveKnockback { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished => _finished;
    public bool KilledByGroundFriction { get; private set; }

    private Vector3 _velocityPxPerUpdate;
    private int _ai0;
    private int _localAi0;
    private int _localAi1;
    private float _spriteDirection = 1f;
    private float _rotationRadians;
    private bool _finished;
    private double _tickAccumulator;
    private Hd2dSprite? _sprite;
    private readonly HashSet<ulong> _hitIds = new();

    public override void _Ready()
    {
        AddToGroup("staff_of_earth_boulder");
        AddToGroup("magic_projectile");
        if (InitialDirection.LengthSquared() < 0.0001f) InitialDirection = Vector3.Forward;
        InitialDirection = InitialDirection.Normalized();
        _velocityPxPerUpdate = InitialDirection * InitialSpeedPxPerUpdate;
        _ai0 = 0;
        _localAi1 = 1;
        _localAi0 = 80;
        UpdatesRemaining = TimeLeftUpdates;
        if (PierceRemaining <= 0) PierceRemaining = DefaultPierce;
        _spriteDirection = _velocityPxPerUpdate.X < 0f ? -1f : 1f;
        BuildVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_261", 1);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "StaffOfEarthSprite",
                SpriteName = "Projectile_261",
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 1f,
                PixelWorldSize = ClassicPxWorld,
                BottomOffsetY = -frames[0].Height * ClassicPxWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.SetProcess(false);
            return;
        }
        AddChild(new MeshInstance3D
        {
            Name = "StaffOfEarthFallback",
            Mesh = new SphereMesh
            {
                Radius = CollisionWidthPx * 0.5f * ClassicPxWorld,
                Height = CollisionHeightPx * ClassicPxWorld,
            },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.55f, 0.43f, 0.27f),
                Roughness = 0.9f,
            },
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        _tickAccumulator += delta * 60.0;
        int ticks = (int)_tickAccumulator;
        _tickAccumulator -= ticks;
        if (ticks > 6) ticks = 6;
        for (int i = 0; i < ticks && !_finished; i++)
            StepSingleTick();
    }

    /// <summary>Advance whole 60 Hz game ticks (two extraUpdates sub-updates per tick).</summary>
    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !_finished; i++)
            StepSingleTick();
    }

    /// <summary>Advance raw projectile updates (extraUpdates granularity).</summary>
    public void StepUpdatesForTest(int updates)
    {
        for (int i = 0; i < updates && !_finished; i++)
            StepSingleUpdate();
    }

    public void SetVelocityPxPerUpdateForTest(Vector3 velocity)
    {
        _velocityPxPerUpdate = velocity;
        _spriteDirection = velocity.X < 0f ? -1f : 1f;
    }

    public void SetAi0ForTest(int ai0) => _ai0 = Mathf.Max(0, ai0);

    public int EffectiveDamageForSpeedPxForTest(float speedPx)
    {
        if (speedPx < NoDamageSpeedPx) return 0;
        if (speedPx < HalfDamageSpeedPx) return Damage / 2;
        return Damage;
    }

    public float EffectiveKnockbackForSpeedPxForTest(float speedPx)
    {
        if (speedPx < NoDamageSpeedPx) return 0f;
        if (speedPx < HalfDamageSpeedPx) return Knockback * 0.5f;
        return Knockback;
    }

    private void StepSingleTick()
    {
        if (_finished) return;
        TicksProcessed++;
        for (int i = 0; i <= DefaultExtraUpdates && !_finished; i++)
            StepSingleUpdate();
    }

    private void StepSingleUpdate()
    {
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        UpdatesProcessed++;

        // AI_014 type 261 block.
        if (_localAi1 == 0) _localAi1 = 1;
        _rotationRadians += _velocityPxPerUpdate.X * 0.05f;
        if (Mathf.Abs(_velocityPxPerUpdate.Y) > 0.00001f)
            _rotationRadians += _spriteDirection * 0.01f;

        _ai0++;
        if (_ai0 > GravityStartAi0)
        {
            if (Mathf.Abs(_velocityPxPerUpdate.Y) <= 0.00001f &&
                HorizontalSpeedPx() > 0.00001f)
            {
                Vector3 horizontal = new(_velocityPxPerUpdate.X, 0f, _velocityPxPerUpdate.Z);
                horizontal *= GroundFrictionPerUpdate;
                _velocityPxPerUpdate = new Vector3(horizontal.X, 0f, horizontal.Z);
                GroundFrictionUpdates++;
                if (horizontal.Length() <= GroundKillSpeedPx)
                {
                    KilledByGroundFriction = true;
                    Finish();
                    return;
                }
            }
            _ai0 = GravityStartAi0;
            _velocityPxPerUpdate.Y -= GravityPxPerUpdate;
            GravityUpdatesApplied++;
        }

        if (_localAi0 > 0) _localAi0--;

        Vector3 previous = GlobalPosition;
        MoveAndCollide();
        if (_finished) return;

        // Projectile.Damage_CanDealDamage excludes 261 while speed < 1.5 px/update.
        float speed = _velocityPxPerUpdate.Length();
        if (speed >= NoDamageSpeedPx)
            TryHitHostilesSwept(previous, GlobalPosition);
        if (_finished) return;

        UpdatesRemaining--;
        if (UpdatesRemaining <= 0)
            Finish();
    }

    private float HorizontalSpeedPx()
    {
        float x = _velocityPxPerUpdate.X;
        float z = _velocityPxPerUpdate.Z;
        return Mathf.Sqrt(x * x + z * z);
    }

    private void MoveAndCollide()
    {
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer?.MainScene;
        if (main?.Terrain == null)
        {
            GlobalPosition += _velocityPxPerUpdate * ClassicPxWorld;
            return;
        }
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null)
        {
            GlobalPosition += _velocityPxPerUpdate * ClassicPxWorld;
            return;
        }

        const float radius = CollisionWidthPx * 0.5f * ClassicPxWorld;
        const float skin = 0.008f;
        Vector3 lastVelocity = _velocityPxPerUpdate;
        bool collidedX = false;
        bool collidedZ = false;
        bool collidedY = false;

        // Horizontal X axis.
        MoveAxis(tool, Vector3.Right, lastVelocity.X, radius, skin, ref collidedX);
        // Horizontal Z axis.
        MoveAxis(tool, Vector3.Back, lastVelocity.Z, radius, skin, ref collidedZ);
        // Vertical Y axis.
        MoveAxis(tool, Vector3.Up, lastVelocity.Y, radius, skin, ref collidedY);

        bool anyCollision = collidedX || collidedZ || collidedY;
        if (!anyCollision) return;

        bool explosiveImpact =
            (collidedX && Mathf.Abs(lastVelocity.X) > ExplosionSpeedThresholdPx) ||
            (collidedZ && Mathf.Abs(lastVelocity.Z) > ExplosionSpeedThresholdPx) ||
            (collidedY && Mathf.Abs(lastVelocity.Y) > ExplosionSpeedThresholdPx);

        // aiStyle 14 explosion check runs on the post-collision velocity change.
        if (explosiveImpact)
            TriggerBoulderExplosion(main, lastVelocity);

        // aiStyle 14 generic bounce: horizontal -0.5 both directions; downward Y bounces
        // -0.5 only when previous downward speed > 1 px/update, otherwise rests.
        bool bounced = false;
        if (collidedX)
        {
            _velocityPxPerUpdate.X = -lastVelocity.X * BounceDamping;
            if (Mathf.Abs(lastVelocity.X) > 0.0001f) bounced = true;
        }
        if (collidedZ)
        {
            _velocityPxPerUpdate.Z = -lastVelocity.Z * BounceDamping;
            if (Mathf.Abs(lastVelocity.Z) > 0.0001f) bounced = true;
        }
        if (collidedY)
        {
            if (lastVelocity.Y < -1f)
            {
                _velocityPxPerUpdate.Y = -lastVelocity.Y * BounceDamping;
                bounced = true;
            }
            else
            {
                _velocityPxPerUpdate.Y = 0f;
            }
        }
        if (bounced) BounceCount++;
        _spriteDirection = _velocityPxPerUpdate.X < 0f ? -1f : 1f;
    }

    private void MoveAxis(VoxelTool tool, Vector3 axis, float componentPx, float radius,
        float skin, ref bool collided)
    {
        if (Mathf.Abs(componentPx) <= 0.000001f) return;
        float step = componentPx * ClassicPxWorld;
        Vector3 dir = axis * Mathf.Sign(componentPx);
        float dist = Mathf.Abs(step);
        var hit = tool.Raycast(GlobalPosition, dir, dist + radius + 0.08f);
        if (hit != null)
        {
            Vector3 normal = hit.Normal.LengthSquared() > 0.01f
                ? hit.Normal.Normalized()
                : -dir;
            if (normal.Dot(dir) < -0.05f)
            {
                float advance = Mathf.Clamp(hit.Distance - radius - skin, 0f, dist);
                GlobalPosition += dir * advance;
                collided = true;
                return;
            }
        }
        GlobalPosition += dir * dist;
    }

    private void TriggerBoulderExplosion(Main main, Vector3 lastVelocity)
    {
        ExplosionCount++;
        // MakeBoulderOfEarthExplosion tiering from velocity magnitude and |vy|.
        float speed = lastVelocity.Length();
        float absY = Mathf.Abs(lastVelocity.Y);
        int tier = speed < 4f || absY < 2f ? 0 : speed < 8f || absY < 4f ? 1 : 2;
        LastExplosionVelocityTier = tier;
        _localAi0 = ExplosionDustTimerUpdates;
        SoundManager.PlayLegacyNamedCue(ExplosionSoundName, GlobalPosition);
        int dustCount = tier == 2 ? 18 : tier == 1 ? 12 : 8;
        VanillaDustBurst.Spawn(main, GlobalPosition, 228, dustCount,
            tier == 2 ? 2.2f : 1.5f, 0.55f, 0.55f, tier == 2 ? 1.1f : 0.8f,
            "staff_of_earth_explosion_dust", tier == 2);
        VanillaDustBurst.Spawn(main, GlobalPosition, 31, 6, 1.0f, 0.5f, 0.45f, 0.8f,
            "staff_of_earth_explosion_dust");
    }

    private bool TryHitHostilesSwept(Vector3 lineStart, Vector3 lineEnd)
    {
        Vector3 ab = lineEnd - lineStart;
        float abLenSq = ab.LengthSquared();
        float radius = 13f * ClassicPxWorld + 0.45f;
        float speed = _velocityPxPerUpdate.Length();
        int effectiveDamage = EffectiveDamageForSpeedPxForTest(speed);
        float effectiveKnockback = EffectiveKnockbackForSpeedPxForTest(speed);
        bool hitAny = false;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (_hitIds.Contains(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 0.0000001f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > radius) continue;
            _hitIds.Add(id);
            Vector3 dir = _velocityPxPerUpdate.LengthSquared() > 0.000001f
                ? _velocityPxPerUpdate.Normalized()
                : InitialDirection;
            if (targetCenter.DistanceTo(GlobalPosition) > 0.001f)
                dir = (targetCenter - GlobalPosition).Normalized();
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            LastEffectiveDamage = effectiveDamage;
            LastEffectiveKnockback = effectiveKnockback;
            hostile.ReceiveDamage(effectiveDamage, dir, effectiveKnockback,
                DamageType.Magic, playerAttack: true, respectInvincibility: true,
                crit: crit, rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            hitAny = true;
            PierceRemaining--;
            if (PierceRemaining <= 0)
            {
                Finish();
                return true;
            }
        }
        return hitAny;
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer?.MainScene;
        if (main != null)
        {
            VanillaDustBurst.Spawn(main, GlobalPosition, 148, 15, 1.5f, 0.55f, 0.5f, 1f,
                "staff_of_earth_death_dust");
            VanillaDustBurst.Spawn(main, GlobalPosition, 228, 3, 1.1f, 0.45f, 0.45f, 0.8f,
                "staff_of_earth_death_dust");
        }
        SoundManager.PlayLegacyNamedCue(DeathSoundName, GlobalPosition);
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
            _sprite.Visible = false;
        QueueFree();
    }
}
