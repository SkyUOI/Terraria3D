using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Rock Golem (NPC 631) hostile Projectile 909 (Rock Golem rock).
/// SetDefaults: width/height 12 px, aiStyle 2, hostile, penetrate 1, tileCollide,
/// 3600-tick timeLeft. AI_002 adds 0.7 px/tick² upward and subtracts 20 ticks
/// from timeLeft every tick; after ai[0] >= 38 the type-909 branch adds
/// 0.4 px/tick² downward and multiplies X by 0.97. The 22x132 sprite sheet
/// holds six 22x22 frames; frame is picked once from 1..6.
/// 2D X drag maps to the 3D horizontal XZ velocity (vanilla has no Z axis).
/// </summary>
public partial class RockGolemRockProjectile : BossHazardProjectile
{
    public const int VanillaProjectileId = 909;
    public const float PixelWorldSize = 0.03125f;
    public const float PixelsPerTickToWorldVelocity = PixelWorldSize * 60f;
    public const float HitboxWidthPx = 12f;
    public const float HitRadius = HitboxWidthPx * 0.5f * PixelWorldSize;
    public const float InitialSpeedPxPerTick = 8f;
    public const float UpwardAccelPxPerTickSq = 0.7f;
    public const float LateDownwardAccelPxPerTickSq = 0.4f;
    public const float LateHorizontalDragPerTick = 0.97f;
    public const int LateGravityTick = 38;
    public const int InitialTimeLeftTicks = 3600;
    public const int TimeLeftDrainPerTick = 20;
    public const int SpriteFramesCount = 6;
    public const int KillDustId = 1;
    public const int KillDustCount = 10;
    public const string KillSoundName = "Dig_0";

    public struct RockState
    {
        public Vector3 VelocityPxPerTick;
        public int Ai0;
        public int Ai1; // random sprite frame 1..6
        public int TimeLeftTicks;
        public bool Finished;
    }

    private RockState _state;
    private float _accumulator;
    private bool _finished;
    private int _frame;

    public Vector3 VelocityPxPerTick
    {
        get => _state.VelocityPxPerTick;
        set => _state.VelocityPxPerTick = value;
    }
    public int Ai0 => _state.Ai0;
    public int Ai1 => _state.Ai1;
    public int TimeLeftTicks => _state.TimeLeftTicks;
    public int SpriteFrame => _state.Ai1;
    public int Frame
    {
        get => _frame;
        set => _frame = Mathf.Clamp(value, 1, SpriteFramesCount);
    }
    public float Knockback { get; set; } = 1f;
    public int TicksProcessed { get; private set; }
    public bool Finished => _finished || _state.Finished;
    public Vector3 WorldVelocity => _state.VelocityPxPerTick * PixelsPerTickToWorldVelocity;

    public static RockState InitialState(Vector3 velocityPxPerTick, int frame = 1) =>
        new()
        {
            VelocityPxPerTick = velocityPxPerTick,
            Ai0 = 0,
            Ai1 = Mathf.Clamp(frame, 1, SpriteFramesCount),
            TimeLeftTicks = InitialTimeLeftTicks,
            Finished = false,
        };

    public static RockState StepState(RockState state)
    {
        if (state.Finished) return state;
        state.TimeLeftTicks -= 1;
        if (state.TimeLeftTicks <= 0)
        {
            state.Finished = true;
            return state;
        }
        // Projectile AI_002: screen velocity.Y -= 0.7 every tick.
        state.VelocityPxPerTick.Y += UpwardAccelPxPerTickSq;
        state.TimeLeftTicks -= TimeLeftDrainPerTick;
        if (state.Ai1 <= 0)
            state.Ai1 = 1;
        state.Ai0 += 1;
        if (state.Ai0 >= LateGravityTick)
        {
            // Type 909: screen velocity.Y += 0.4; velocity.X *= 0.97.
            state.VelocityPxPerTick.Y -= LateDownwardAccelPxPerTickSq;
            state.VelocityPxPerTick.X *= LateHorizontalDragPerTick;
            state.VelocityPxPerTick.Z *= LateHorizontalDragPerTick;
        }
        if (state.TimeLeftTicks <= 0)
            state.Finished = true;
        return state;
    }

    public static RockGolemRockProjectile? Spawn(Main? main, Player? target,
        Vector3 origin, Vector3 velocityPxPerTick, int damage)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) || !main.IsInsideTree())
            return null;
        int frame = GD.RandRange(1, SpriteFramesCount);
        var rock = new RockGolemRockProjectile
        {
            Name = "RockGolemRock909",
            Damage = damage,
            TargetPlayer = target,
            HitDamageType = DamageType.Contact,
            BannerSource = "RockGolem",
            Radius = HitRadius,
            Knockback = 1f,
            LifeSeconds = 60f,
            Armed = false,
            SpriteName = "Projectile_909",
            SpriteFrames = SpriteFramesCount,
            SpritePixelWorldSize = PixelWorldSize,
            SpriteFps = 8f,
            BoltColor = new Color(0.62f, 0.60f, 0.56f),
            Frame = frame,
        };
        rock._state = InitialState(velocityPxPerTick, frame);
        main.AddChild(rock);
        rock.GlobalPosition = origin;
        return rock;
    }

    public override void _Ready()
    {
        if (_frame <= 0)
            Frame = GD.RandRange(1, SpriteFramesCount);
        if (_state.TimeLeftTicks <= 0)
            _state = InitialState(_state.VelocityPxPerTick, _frame);
        _state.Ai1 = _frame;
        base._Ready();
        AddToGroup("rock_golem_projectile909");
        var sprite = GetNodeOrNull<Hd2dSprite>("HazardSprite");
        if (sprite != null)
        {
            sprite.SetProcess(false);
            sprite.ShowFrame(Mathf.Clamp(_frame - 1, 0, SpriteFramesCount - 1));
        }
        Velocity = WorldVelocity;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished || _finished || IsQueuedForDeletion()) return;
        float dt = (float)delta;
        if (dt <= 0f) return;
        _accumulator += dt * 60f;
        int steps = (int)_accumulator;
        if (steps <= 0) return;
        _accumulator -= steps;
        steps = Mathf.Min(steps, 10);
        for (int i = 0; i < steps; i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion() ||
                Finished || _finished)
                return;
            StepOneTick();
        }
        Velocity = WorldVelocity;
    }

    private void StepOneTick()
    {
        if (_finished || _state.Finished) return;
        TicksProcessed++;
        _state = StepState(_state);
        if (_state.Finished)
        {
            Finish(false);
            return;
        }
        Vector3 stepWorld = _state.VelocityPxPerTick * PixelWorldSize;
        Vector3 next = GlobalPosition + stepWorld;
        var main = TargetPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (stepWorld.LengthSquared() > 0.00000001f && main?.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                float dist = stepWorld.Length();
                var hit = tool.Raycast(GlobalPosition, stepWorld / dist,
                    dist + HitRadius);
                if (hit != null)
                {
                    Finish(false);
                    return;
                }
            }
        }
        GlobalPosition = next;
        Velocity = WorldVelocity;
        if (TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer) &&
            !TargetPlayer.IsDead)
        {
            Vector3 center = TargetPlayer.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) <= HitRadius + 0.75f)
            {
                Vector3 dir = _state.VelocityPxPerTick.LengthSquared() > 0.000001f
                    ? _state.VelocityPxPerTick.Normalized()
                    : Vector3.Forward;
                int damage = TargetPlayer.BannerDamage(
                    BannerSource, Damage, incoming: true);
                if (Damage > 0)
                    TargetPlayer.TakeDamage(damage, dir, Knockback,
                        HitDamageType);
                Finish(true);
                return;
            }
        }
    }

    private void Finish(bool hitPlayer)
    {
        if (_finished) return;
        _finished = true;
        RecordImpact(GlobalPosition, hitPlayer);
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        if (main != null)
        {
            VanillaDustBurst.Spawn(main, GlobalPosition, KillDustId,
                KillDustCount, 0.8f, 0.5f, 0.4f, 0.75f,
                "rock_golem_rock_dust");
        }
        SoundManager.PlayLegacyNamedCue(KillSoundName);
        QueueFree();
    }

    /// <summary>Deterministic runtime smoke hook: advance exactly N fixed 60 Hz ticks.</summary>
    public void AdvanceRockForTest(int ticks)
    {
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion() ||
                Finished || _finished)
                return;
            StepOneTick();
        }
        Velocity = WorldVelocity;
    }
}
