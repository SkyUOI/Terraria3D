using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 532 (Bone Glove crossbone), aiStyle 1:
/// - Spawned by Player.ItemCheck when Bone Glove (item 3245) is equipped,
///   boneGloveTimer == 0, itemAnimation > 0 and the used item has damage > 0.
///   The accessory sets a 60-tick cooldown and fires from player center toward
///   ApplyRangeCompensation(0.2, center, mouse) at 10 px/update with damage 25, KB 5.
/// - SetDefaults: width/height 16, aiStyle 1, friendly, penetrate 3, extraUpdates 1
///   (two updates per tick), usesLocalNPCImmunity with 5-tick localNPCHitCooldown,
///   armorPenetration 25, default timeLeft 3600 updates.
/// - AI_001: ai[0] increments twice per update (type 532 line + standard flag3 line),
///   clamps at 15 and adds 0.1 px/update^2 gravity from the 8th update onward (tick 4).
///   rotation += 0.2 + |velocity.X| * 0.1 each update.
/// - Tile collision: each altered axis reflects at -0.75x; vertical bounces also when the
///   post-collision Y is zero (with lastVelocity.Y * -0.75); velocity is then divided by
///   (lastLength / newLength), penetrate decrements, and HitTiles effect plays.
/// 3D mapping: 2D X maps to 3D X/Z aim directions and 2D Y maps to world Y; axis-separated
/// voxel raycasts handle terrain; per-target local immunity uses 60 Hz tick counters;
/// authentic 22x22 sprite is a fixed-Y HD2D billboard and 2D spin is state-only.
/// </summary>
public partial class BoneGloveCrossboneProjectile : Node3D
{
    public const int VanillaProjectileId = 532;
    public const float ClassicPxWorld = 0.5f / 16f;
    public const int WidthPx = 16;
    public const int HeightPx = 16;
    public const float ShootSpeedPxPerUpdate = 10f;
    public const float GravityPxPerUpdate = 0.1f;
    public const int DefaultPierce = 3;
    public const int DefaultExtraUpdates = 1;
    public const int DefaultTimeLeftUpdates = 3600;
    public const int LocalNPCHitCooldownTicks = 5;
    public const int ArmorPenetrationValue = 25;
    public const float BounceDamping = 0.75f;

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 25;
    public float Knockback { get; set; } = 5f;
    public int ArmorPenetration { get; set; } = ArmorPenetrationValue;
    public bool ApplyDamageVariance { get; set; }
    public Vector3 InitialDirection { get; set; } = Vector3.Forward;
    public int PierceRemaining { get; set; } = DefaultPierce;
    public int TimeLeftUpdates { get; set; } = DefaultTimeLeftUpdates;

    public int ProjectileId => VanillaProjectileId;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public int UpdatesRemaining { get; private set; } = DefaultTimeLeftUpdates;
    public int Ai0 => _ai0;
    public float RotationRadians => _rotationRadians;
    public float CurrentSpeedPxPerUpdate => _velocityPxPerUpdate.Length();
    public Vector3 VelocityPxPerUpdate => _velocityPxPerUpdate;
    public int GravityUpdatesApplied { get; private set; }
    public int BounceCount { get; private set; }
    public int HitsRegistered { get; private set; }
    public int LastEffectiveDamage { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished => _finished;

    private Vector3 _velocityPxPerUpdate;
    private int _ai0;
    private float _rotationRadians;
    private bool _finished;
    private double _tickAccumulator;
    private Hd2dSprite? _sprite;
    private readonly Dictionary<ulong, int> _localNpcImmunityTicks = new();

    public override void _Ready()
    {
        AddToGroup("bone_glove_crossbone");
        AddToGroup("magic_projectile");
        if (InitialDirection.LengthSquared() < 0.0001f) InitialDirection = Vector3.Forward;
        InitialDirection = InitialDirection.Normalized();
        _velocityPxPerUpdate = InitialDirection * ShootSpeedPxPerUpdate;
        UpdatesRemaining = TimeLeftUpdates;
        if (PierceRemaining <= 0) PierceRemaining = DefaultPierce;
        BuildVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_532", 1);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "BoneGloveCrossboneSprite",
                SpriteName = "Projectile_532",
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
            Name = "BoneGloveCrossboneFallback",
            Mesh = new SphereMesh
            {
                Radius = WidthPx * 0.5f * ClassicPxWorld,
                Height = HeightPx * ClassicPxWorld,
            },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.9f, 0.88f, 0.8f),
                Roughness = 0.8f,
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

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !_finished; i++)
            StepSingleTick();
    }

    public void StepUpdatesForTest(int updates)
    {
        for (int i = 0; i < updates && !_finished; i++)
            StepSingleUpdate();
    }

    public void SetVelocityPxPerUpdateForTest(Vector3 velocity) =>
        _velocityPxPerUpdate = velocity;

    public void SetAi0ForTest(int ai0) => _ai0 = Mathf.Max(0, ai0);

    public int LocalImmunityTicksForTest(ulong instanceId) =>
        _localNpcImmunityTicks.TryGetValue(instanceId, out int ticks) ? ticks : 0;

    private void StepSingleTick()
    {
        if (_finished) return;
        TicksProcessed++;
        // Vanilla Projectile.Update decrements local immunity counters once per game tick
        // before looping extraUpdates sub-updates.
        if (_localNpcImmunityTicks.Count > 0)
        {
            var keys = new List<ulong>(_localNpcImmunityTicks.Keys);
            foreach (ulong key in keys)
            {
                int remaining = _localNpcImmunityTicks[key] - 1;
                if (remaining <= 0) _localNpcImmunityTicks.Remove(key);
                else _localNpcImmunityTicks[key] = remaining;
            }
        }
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

        // AI_001 type 532 line increments ai[0] once, the generic flag3 switch adds a
        // second increment, then the ai[0] >= 15 branch clamps and adds gravity.
        _ai0++;
        _ai0++;
        if (_ai0 >= 15)
        {
            _ai0 = 15;
            _velocityPxPerUpdate.Y -= GravityPxPerUpdate;
            GravityUpdatesApplied++;
        }
        _rotationRadians += 0.2f + Mathf.Abs(_velocityPxPerUpdate.X) * 0.1f;

        Vector3 previous = GlobalPosition;
        MoveAndCollide();
        if (_finished) return;
        TryHitHostilesSwept(previous, GlobalPosition);
        if (_finished) return;

        UpdatesRemaining--;
        if (UpdatesRemaining <= 0)
            Finish();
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

        const float radius = WidthPx * 0.5f * ClassicPxWorld;
        const float skin = 0.008f;
        Vector3 lastVelocity = _velocityPxPerUpdate;
        bool collidedX = false;
        bool collidedZ = false;
        bool collidedY = false;

        MoveAxis(tool, Vector3.Right, lastVelocity.X, radius, skin, ref collidedX);
        MoveAxis(tool, Vector3.Back, lastVelocity.Z, radius, skin, ref collidedZ);
        MoveAxis(tool, Vector3.Up, lastVelocity.Y, radius, skin, ref collidedY);

        if (!collidedX && !collidedZ && !collidedY) return;

        Vector3 bounced = lastVelocity;
        if (collidedX) bounced.X = -lastVelocity.X * BounceDamping;
        if (collidedZ) bounced.Z = -lastVelocity.Z * BounceDamping;
        // Vanilla vertical condition ((velocity.Y != lastVelocity.Y && lastVelocity.Y > 2)
        // || velocity.Y == 0) is true for any vertical terrain collision where the axis
        // was zeroed, reflecting the previous vertical velocity at -0.75.
        if (collidedY) bounced.Y = -lastVelocity.Y * BounceDamping;

        float lastLen = lastVelocity.Length();
        float newLen = bounced.Length();
        float ratio = newLen > 0.000001f ? lastLen / newLen : 0f;
        if (ratio == 0f) ratio = 1f;
        _velocityPxPerUpdate = bounced / ratio;
        PierceRemaining--;
        BounceCount++;
        if (main != null)
        {
            VanillaDustBurst.Spawn(main, GlobalPosition, 1, 4, 0.8f, 0.35f, 0.35f, 0.6f,
                "bone_glove_crossbone_bounce_dust");
        }
        if (PierceRemaining <= 0)
            Finish();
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

    private void TryHitHostilesSwept(Vector3 lineStart, Vector3 lineEnd)
    {
        Vector3 ab = lineEnd - lineStart;
        float abLenSq = ab.LengthSquared();
        float radius = WidthPx * 0.5f * ClassicPxWorld + 0.45f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (_localNpcImmunityTicks.TryGetValue(id, out int immune) && immune > 0)
                continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 0.0000001f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > radius) continue;
            Vector3 dir = _velocityPxPerUpdate.LengthSquared() > 0.000001f
                ? _velocityPxPerUpdate.Normalized()
                : InitialDirection;
            if (targetCenter.DistanceTo(GlobalPosition) > 0.001f)
                dir = (targetCenter - GlobalPosition).Normalized();
            LastEffectiveDamage = Damage;
            hostile.ReceiveDamage(Damage, dir, Knockback, DamageType.Magic,
                playerAttack: true, respectInvincibility: true, crit: false,
                rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            _localNpcImmunityTicks[id] = LocalNPCHitCooldownTicks;
            PierceRemaining--;
            if (PierceRemaining <= 0)
            {
                Finish();
                return;
            }
        }
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
            _sprite.Visible = false;
        QueueFree();
    }
}
