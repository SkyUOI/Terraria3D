using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 837 (Book of Skulls), aiStyle 1:
/// - Item 1313: mana 18, useTime/useAnimation 32, shootSpeed 4.5, damage 29, KB 3.5,
///   autoReuse, noMelee, UseSound Item8. Projectile 837: 26x26 sprite hitbox with
///   10x10 collision core, friendly/magic, penetrate 3, tileCollide false, timeLeft 480,
///   extraUpdates 0, frame cycles 0..2 each update, alpha starts 255 and loses 50 then
///   25 each update.
/// - AI_001: localAI0 stores initial speed (4.5 px/update). Nearest chaseable NPC within
///   300 px Manhattan with line of sight is acquired and homing remains active while the
///   retained target stays within 1000 px. Steering is
///   (velocity * 19 + normalizedDirection * speed) / 20. Gravity +0.1 px/update starts
///   once ai[0] reaches 15. While the projectile center is inside a solid tile and
///   timeLeft &gt; 33, timeLeft loses an extra 33 per update.
/// 3D mapping: world-space 60 Hz fixed ticks; 3D Manhattan target scan with voxel
/// line-of-sight raycast; swept sphere hit test using the 10x10 vanilla collision core;
/// gravity mapped to -Y; authentic 3-frame (26x30) HD2D fixed-Y billboard. Vanilla 2D
/// rotation and alpha fade are tracked in CurrentOpacity/RotationRadians state but not
/// applied to the billboard.
/// </summary>
public partial class BookOfSkullsProjectile : Node3D
{
    public const int VanillaProjectileId = 837;
    public const float ClassicPxWorld = 0.5f / 16f;
    public const float SpeedPxPerUpdate = 4.5f;
    public const float GravityPxPerUpdate = 0.1f;
    public const int AcquireRangePx = 300;
    public const int RetainRangePx = 1000;
    public const int FrameCount = 3;
    public const int DefaultTimeLeftTicks = 480;
    public const int SolidTileTimeLossTicks = 33;
    public const int DefaultPierce = 3;
    public const int CollisionWidthPx = 10;
    public const int CollisionHeightPx = 10;

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 29;
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public float Knockback { get; set; } = 3.5f;
    public int ArmorPenetration { get; set; }
    public Vector3 InitialDirection { get; set; } = Vector3.Forward;
    public int TimeLeftTicks { get; set; } = DefaultTimeLeftTicks;
    public int PierceRemaining { get; set; } = DefaultPierce;

    public int ProjectileId => VanillaProjectileId;
    public float SpeedPxPerTick => SpeedPxPerUpdate;
    public float SpeedWorldPerSecond => SpeedPxPerUpdate * ClassicPxWorld * 60f;
    public int SimulatedTicks { get; private set; }
    public int TicksRemaining { get; private set; } = DefaultTimeLeftTicks;
    public int CurrentFrame { get; private set; }
    public float CurrentOpacity { get; private set; }
    public float RotationRadians { get; private set; }
    public int GravityStepsApplied { get; private set; }
    public int SolidTileTicks { get; private set; }
    public int HomingSteers { get; private set; }
    public string TargetTypeId { get; private set; } = string.Empty;
    public bool TargetRetained { get; private set; }
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished => _finished;
    public Vector3 VelocityWorldPerTick => _velocityWorldPerTick;
    public Vector3 VelocityPxPerTick => _velocityWorldPerTick / ClassicPxWorld;

    private Vector3 _velocityWorldPerTick;
    private float _storedSpeedWorldPerTick;
    private Entity? _target;
    private bool _finished;
    private int _alpha = 255;
    private double _tickAccumulator;
    private Hd2dSprite? _sprite;
    private readonly HashSet<ulong> _hitIds = new();

    public override void _Ready()
    {
        AddToGroup("book_of_skulls_projectile");
        AddToGroup("magic_projectile");
        if (InitialDirection.LengthSquared() < 0.0001f) InitialDirection = Vector3.Forward;
        InitialDirection = InitialDirection.Normalized();
        _storedSpeedWorldPerTick = SpeedPxPerUpdate * ClassicPxWorld;
        _velocityWorldPerTick = InitialDirection * _storedSpeedWorldPerTick;
        TicksRemaining = TimeLeftTicks;
        if (PierceRemaining <= 0) PierceRemaining = DefaultPierce;
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_837", FrameCount);
        if (frames.Length == 0) return;
        _sprite = new Hd2dSprite
        {
            Name = "BookOfSkullsSprite",
            SpriteName = "Projectile_837",
            TotalFrames = FrameCount,
            SheetColumns = 1,
            SheetRows = FrameCount,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = FrameCount,
            AnimationFps = 0f,
            PixelWorldSize = ClassicPxWorld,
            BottomOffsetY = -frames[0].Height * ClassicPxWorld * 0.5f,
            AlwaysAnimate = false,
        };
        AddChild(_sprite);
        _sprite.SetProcess(false);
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
        int steps = (int)_tickAccumulator;
        _tickAccumulator -= steps;
        if (steps > 6) steps = 6;
        for (int i = 0; i < steps && !_finished; i++)
            StepSingleTick();
        UpdateVisual();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !_finished; i++)
            StepSingleTick();
        UpdateVisual();
    }

    private void StepSingleTick()
    {
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        SimulatedTicks++;

        // AI_001 type 270/837 block: alpha decay, frame cycle.
        _alpha = Mathf.Max(0, _alpha - 50);
        if (_alpha > 0) _alpha = Mathf.Max(0, _alpha - 25);
        CurrentOpacity = 1f - _alpha / 255f;
        CurrentFrame++;
        if (CurrentFrame > 2) CurrentFrame = 0;

        // AI_001 type 207/837 block: solid-tile timeLeft drain uses the pre-decrement value.
        if (IsCenterInsideSolid() && TicksRemaining > SolidTileTimeLossTicks)
        {
            TicksRemaining -= SolidTileTimeLossTicks;
            SolidTileTicks++;
        }

        if (_storedSpeedWorldPerTick <= 0f)
            _storedSpeedWorldPerTick = _velocityWorldPerTick.Length();
        if (_storedSpeedWorldPerTick <= 0f)
            _storedSpeedWorldPerTick = SpeedPxPerUpdate * ClassicPxWorld;

        UpdateTargetAndHoming();

        if (SimulatedTicks >= 15)
        {
            _velocityWorldPerTick.Y -= GravityPxPerUpdate * ClassicPxWorld;
            GravityStepsApplied++;
        }
        if (_velocityWorldPerTick.LengthSquared() > 0.0000001f)
            RotationRadians = Mathf.Atan2(_velocityWorldPerTick.Y,
                _velocityWorldPerTick.X);

        Vector3 previous = GlobalPosition;
        Vector3 next = previous + _velocityWorldPerTick;
        if (next.Y < -100f) next.Y = -100f;
        TryHitHostilesSwept(previous, next);
        if (_finished) return;
        GlobalPosition = next;
        TicksRemaining--;
        if (TicksRemaining <= 0)
            Finish();
    }

    private bool IsCenterInsideSolid()
    {
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(GlobalPosition);
        var cell = new Vector3I(
            Mathf.FloorToInt(local.X),
            Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        return Blocks.IsSolidModel(main.GetVoxelModel(cell));
    }

    private void UpdateTargetAndHoming()
    {
        const float px = ClassicPxWorld;
        bool targetUsable = false;
        if (_target != null)
        {
            if (!GodotObject.IsInstanceValid(_target) || _target.IsDead ||
                _target.IsQueuedForDeletion() || _target.DamageImmune)
            {
                // Vanilla resets ai[1] to 0 and skips scanning until the next update.
                _target = null;
                TargetRetained = false;
                TargetTypeId = string.Empty;
                return;
            }
            Vector3 tc = _target.GlobalPosition + Vector3.Up * 0.6f;
            float manhattanPx = (Mathf.Abs(tc.X - GlobalPosition.X) +
                Mathf.Abs(tc.Y - GlobalPosition.Y) +
                Mathf.Abs(tc.Z - GlobalPosition.Z)) / px;
            targetUsable = manhattanPx < RetainRangePx;
        }
        else
        {
            Entity? best = null;
            float bestDist = AcquireRangePx;
            foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
            {
                if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                    hostile.DamageImmune) continue;
                Vector3 tc = hostile.GlobalPosition + Vector3.Up * 0.6f;
                float manhattanPx = (Mathf.Abs(tc.X - GlobalPosition.X) +
                    Mathf.Abs(tc.Y - GlobalPosition.Y) +
                    Mathf.Abs(tc.Z - GlobalPosition.Z)) / px;
                if (manhattanPx >= bestDist) continue;
                if (!HasClearTerrainLine(GlobalPosition, tc)) continue;
                bestDist = manhattanPx;
                best = hostile;
            }
            if (best != null)
            {
                _target = best;
                Vector3 tc = best.GlobalPosition + Vector3.Up * 0.6f;
                float manhattanPx = (Mathf.Abs(tc.X - GlobalPosition.X) +
                    Mathf.Abs(tc.Y - GlobalPosition.Y) +
                    Mathf.Abs(tc.Z - GlobalPosition.Z)) / px;
                targetUsable = manhattanPx < RetainRangePx;
            }
        }
        TargetRetained = _target != null;
        if (_target == null)
        {
            TargetTypeId = string.Empty;
            return;
        }
        TargetTypeId = _target.TypeId;
        if (!targetUsable) return;
        Vector3 targetCenter = _target.GlobalPosition + Vector3.Up * 0.6f;
        Vector3 toTarget = targetCenter - GlobalPosition;
        if (toTarget.LengthSquared() < 0.000001f) return;
        Vector3 desired = toTarget.Normalized() * _storedSpeedWorldPerTick;
        _velocityWorldPerTick = (_velocityWorldPerTick * 19f + desired) / 20f;
        HomingSteers++;
    }

    private bool HasClearTerrainLine(Vector3 from, Vector3 to)
    {
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        return tool.Raycast(from, delta / dist, dist) == null;
    }

    private bool TryHitHostilesSwept(Vector3 lineStart, Vector3 lineEnd)
    {
        Vector3 ab = lineEnd - lineStart;
        float abLenSq = ab.LengthSquared();
        float radius = CollisionWidthPx * 0.5f * ClassicPxWorld + 0.45f;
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
            if (targetCenter.DistanceTo(closest) > radius)
                continue;
            _hitIds.Add(id);
            Vector3 dir = _velocityWorldPerTick.LengthSquared() > 0.0000001f
                ? _velocityWorldPerTick.Normalized()
                : InitialDirection;
            if (targetCenter.DistanceTo(GlobalPosition) > 0.001f)
                dir = (targetCenter - GlobalPosition).Normalized();
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            hostile.ReceiveDamage(Damage, dir, Knockback, DamageType.Magic,
                playerAttack: true, respectInvincibility: true, crit: crit,
                rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            PierceRemaining--;
            if (PierceRemaining <= 0)
            {
                Finish();
                return true;
            }
        }
        return false;
    }

    private void UpdateVisual()
    {
        if (_sprite == null || !GodotObject.IsInstanceValid(_sprite)) return;
        _sprite.ShowFrame(CurrentFrame);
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
