using System;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Scourge of the Corruptor tiny eater Projectile 307:
/// - SetDefaults: width/height 16, aiStyle 36, friendly, penetrate 1, alpha 255,
///   melee, timeLeft 600, extraUpdates 3 (4 updates per 60 Hz tick initially).
/// - AI_036 type 307: alpha -= 50/update until 0, then extraUpdates becomes 0; 2-frame
///   animation advances every 6 updates; after ai[0] &gt; 30 (clamped to 30) it targets
///   the nearest hostile within 800 px Manhattan distance with line of sight, else aims
///   100 px ahead of its velocity; target speed 13 px/update with 0.35 px/update^2
///   per-axis acceleration (2x acceleration when crossing zero toward the target).
/// - Tile collision: while ai[1] &lt; 5 it increments ai[1] and reflects the impacted
///   axes; later tile collisions kill it.
/// - Penetrate 1 bypasses generic target i-frames (vanilla flag3) and is removed on hit.
/// 3D mapping: 2D X/Y maps to the 3D movement vector (Y up); line-of-sight uses voxel
/// raycasts; target search uses the same 800 px Manhattan threshold in 3D. The 2-frame
/// 16x36 sheet uses the frame cadence above.
/// </summary>
public partial class ScourgeTinyEaterProjectile : Node3D
{
    public const int VanillaProjectileId = 307;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 16;
    public const int HeightPx = 16;
    public const int DefaultExtraUpdates = 3;
    public const int DefaultTimeLeftUpdates = 600;
    public const float HomingStartUpdates = 30f;
    public const float HomingRangePx = 800f;
    public const float HomingSpeedPxPerUpdate = 13f;
    public const float HomingAccelPxPerUpdate = 0.35f;
    public const float MaxBounces = 5f;
    public const int SpriteFrames = 2;
    public const int FrameAdvanceUpdates = 6;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "ScourgeoftheCorruptor";
    public int ProjectileId => VanillaProjectileId;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public float Knockback { get; set; }
    public int ArmorPenetration { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public int ExtraUpdates { get; private set; } = DefaultExtraUpdates;
    public int RemainingUpdates { get; private set; } = DefaultTimeLeftUpdates;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public float Ai0 { get; private set; }
    public float Ai1 { get; private set; }
    public int BounceCount { get; private set; }
    public float Alpha { get; private set; } = 255f;
    public float RotationRadians { get; private set; }
    public int Frame { get; private set; }
    public int FrameCounter { get; private set; }
    public bool Finished { get; private set; }
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public string HomingTargetTypeId { get; private set; } = string.Empty;
    public bool HasHomingTarget => !string.IsNullOrEmpty(HomingTargetTypeId);
    /// <summary>Vanilla 307 starts with friendly=false and only sets friendly=true on target acquisition.</summary>
    public bool IsFriendly { get; private set; }
    public Vector3 LastHomingTargetPoint { get; private set; }
    public int HomingSearchCount { get; private set; }

    private double _tickAccumulator;
    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        AddToGroup("scourge_tiny_eater");
        BuildVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_307", SpriteFrames);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "ScourgeTinyEaterSprite",
                SpriteName = "Projectile_307",
                TotalFrames = SpriteFrames,
                SheetColumns = 1,
                SheetRows = SpriteFrames,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 10f,
                PixelWorldSize = PxWorld,
                BottomOffsetY = -18f * PxWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.SetProcess(false);
            _sprite.ShowFrame(0);
        }
        _light = new OmniLight3D
        {
            Name = "ScourgeTinyEaterLight",
            LightColor = new Color(0.55f, 0.8f, 0.3f),
            LightEnergy = 0.55f,
            OmniRange = 2.2f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        _tickAccumulator += delta * 60.0;
        int ticks = (int)_tickAccumulator;
        _tickAccumulator -= ticks;
        if (ticks > 8) ticks = 8;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepUpdatesForTest(int updates)
    {
        for (int i = 0; i < updates && !Finished; i++)
            StepUpdate();
    }

    private void StepTick()
    {
        if (Finished) return;
        TicksProcessed++;
        int updates = ExtraUpdates + 1;
        for (int i = 0; i < updates && !Finished; i++)
            StepUpdate();
        UpdateVisual();
    }

    private void StepUpdate()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }

        if (Alpha > 0f)
            Alpha -= 50f;
        else
            ExtraUpdates = 0;
        if (Alpha < 0f) Alpha = 0f;

        float vy2D = -VelocityPxPerUpdate.Y;
        RotationRadians = Mathf.Atan2(vy2D, VelocityPxPerUpdate.X) - 1.57f;
        FrameCounter++;
        if (FrameCounter >= FrameAdvanceUpdates)
        {
            FrameCounter = 0;
            Frame++;
            if (Frame >= SpriteFrames) Frame = 0;
        }

        Ai0++;
        Vector3 center = GlobalPosition;
        Vector3 targetPoint = center + VelocityPxPerUpdate * 100f;
        if (Ai0 > HomingStartUpdates)
        {
            Ai0 = HomingStartUpdates;
            HomingSearchCount++;
            Entity? best = FindHomingTarget(center);
            if (best != null)
            {
                HomingTargetTypeId = best.TypeId;
                IsFriendly = true;
                targetPoint = best.GlobalPosition + Vector3.Up * 0.6f;
            }
            else
            {
                HomingTargetTypeId = string.Empty;
            }
        }
        LastHomingTargetPoint = targetPoint;

        Vector3 toTarget = targetPoint - center;
        float dist = toTarget.Length();
        Vector3 desired = dist > 0.0001f
            ? toTarget / dist * HomingSpeedPxPerUpdate
            : Vector3.Zero;
        float vx = VelocityPxPerUpdate.X;
        float vy = VelocityPxPerUpdate.Y;
        float vz = VelocityPxPerUpdate.Z;
        AccelerateAxis(ref vx, desired.X);
        AccelerateAxis(ref vy, desired.Y);
        AccelerateAxis(ref vz, desired.Z);
        VelocityPxPerUpdate = new Vector3(vx, vy, vz);

        Vector3 oldPos = GlobalPosition;
        Vector3 step = VelocityPxPerUpdate * PxWorld;
        float stepLength = step.Length();
        bool collidedTile = false;
        Vector3 hitNormal = Vector3.Up;
        if (stepLength > 0.00001f)
        {
            Vector3 dir = step / stepLength;
            if (RaycastsTerrain(oldPos, dir, stepLength + 0.18f, out Vector3 normal))
            {
                collidedTile = true;
                hitNormal = normal;
                GlobalPosition = oldPos;
            }
            else
            {
                GlobalPosition = oldPos + step;
            }
        }
        if (collidedTile)
        {
            if (Ai1 < MaxBounces)
            {
                Ai1++;
                BounceCount++;
                Vector3 v = VelocityPxPerUpdate;
                if (Mathf.Abs(hitNormal.Y) >= Mathf.Abs(hitNormal.X) &&
                    Mathf.Abs(hitNormal.Y) >= Mathf.Abs(hitNormal.Z))
                    v.Y = -v.Y;
                else if (Mathf.Abs(hitNormal.X) >= Mathf.Abs(hitNormal.Z))
                    v.X = -v.X;
                else
                    v.Z = -v.Z;
                VelocityPxPerUpdate = v;
                GlobalPosition += hitNormal.Normalized() * 0.03f;
            }
            else
            {
                Finish();
                return;
            }
        }

        if (TryHitHostile())
        {
            Finish();
            return;
        }

        UpdatesProcessed++;
        RemainingUpdates--;
        if (RemainingUpdates <= 0)
            Finish();
    }

    private static void AccelerateAxis(ref float velocity, float desired)
    {
        const float accel = HomingAccelPxPerUpdate;
        if (velocity < desired)
        {
            velocity += accel;
            if (velocity < 0f && desired > 0f)
                velocity += accel * 2f;
        }
        else if (velocity > desired)
        {
            velocity -= accel;
            if (velocity > 0f && desired < 0f)
                velocity -= accel * 2f;
        }
    }

    private Entity? FindHomingTarget(Vector3 center)
    {
        Entity? best = null;
        float bestDistance = float.MaxValue;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            Vector3 delta = targetCenter - center;
            float manhattanPx = (Mathf.Abs(delta.X) + Mathf.Abs(delta.Y) +
                Mathf.Abs(delta.Z)) / PxWorld;
            if (manhattanPx >= HomingRangePx || manhattanPx >= bestDistance) continue;
            if (!HasClearLine(center, targetCenter)) continue;
            best = hostile;
            bestDistance = manhattanPx;
        }
        return best;
    }

    private bool HasClearLine(Vector3 from, Vector3 to)
    {
        Main? main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        return tool.Raycast(from, delta / dist, dist) == null;
    }

    private bool RaycastsTerrain(Vector3 start, Vector3 dir, float distance, out Vector3 normal)
    {
        normal = Vector3.Up;
        Main? main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        var hit = tool.Raycast(start, dir, distance);
        if (hit == null) return false;
        normal = hit.Normal.LengthSquared() > 0.01f ? hit.Normal.Normalized() : -dir;
        return true;
    }

    private bool TryHitHostile()
    {
        if (!IsFriendly) return false;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float radius = WidthPx * 0.5f * PxWorld + 0.35f;
            if (targetCenter.DistanceTo(GlobalPosition) > radius) continue;

            int damage = Damage;
            if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(hostile, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 dir = VelocityPxPerUpdate.LengthSquared() > 0.0001f
                ? VelocityPxPerUpdate.Normalized()
                : Vector3.Up;
            if (targetCenter.DistanceTo(GlobalPosition) > 0.001f)
                dir = (targetCenter - GlobalPosition).Normalized();
            hostile.ReceiveDamage(damage, dir, Knockback, DamageType.Melee,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
            LastHitTypeId = hostile.TypeId;
            HitsRegistered++;
            return true;
        }
        return false;
    }

    private void UpdateVisual()
    {
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
        {
            _sprite.ShowFrame(Frame);
            _sprite.Visible = Alpha < 255f;
        }
        if (_light != null)
            _light.LightEnergy = 0.55f * (1f - Mathf.Clamp(Alpha / 255f, 0f, 1f));
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite)) _sprite.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }
}
