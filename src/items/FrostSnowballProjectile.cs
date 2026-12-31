using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla hostile Projectile 109 Snowball fired by Frost Legion NPC 143
/// (Snowman Gangsta, damage 25, speed 12 px/tick horizontal) and NPC 145
/// (Snow Balla, damage 35, speed 10 px/tick aimed at the player's top).
/// SetDefaults: 10x10 tile-colliding projectile, aiStyle 10, hostile,
/// penetrate -1, coldDamage true, knockback 6, default timeLeft 300 (both
/// AI_038 spawns set ai[0]=2), scale 0.9. AI_010 for type 109 has no gravity
/// branch (the "ai[0]==2" gravity is explicitly skipped for type 109);
/// rotation advances 0.1 rad/tick and velocity.Y is capped at 10. On kill it
/// plays SoundID.Dig (sound 0) and emits 5 Dust 51 at 0.6 scale.
/// Hitbox radius maps 10 px -> 0.15625 world units; sprite is the 14x14
/// Projectile_109.png. 2D X maps to the 3D horizontal plane.
/// </summary>
public partial class FrostSnowballProjectile : Node3D
{
    public const int VanillaProjectileId = 109;
    public const float PixelWorldSize = 0.03125f;
    public const float SpritePixelWorldSize = 0.028125f; // 0.03125 * vanilla scale 0.9
    public const float PixelsPerTickToWorldVelocity = PixelWorldSize * 60f;
    public const float HitboxWidthPx = 10f;
    public const float HitRadius = HitboxWidthPx * 0.5f * PixelWorldSize;
    public const float Knockback = 6f;
    public const int InitialTimeLeftTicks = 300;
    public const int KillDustId = 51;
    public const int KillDustCount = 5;
    public const string KillSoundName = "Dig_0";
    public const float RotationPerTick = 0.1f;

    public Vector3 VelocityPxPerTick { get; set; }
    public Vector3 Velocity => VelocityPxPerTick * PixelsPerTickToWorldVelocity;
    public int Damage { get; set; }
    public float LifeSeconds => InitialTimeLeftTicks / 60f;
    public float Radius => HitRadius;
    public Player? TargetPlayer { get; set; }
    public string BannerSource { get; set; } = string.Empty;
    public string SpriteName => "Projectile_109";
    public int Ai0 { get; set; } = 2;
    public int TimeLeftTicks { get; private set; } = InitialTimeLeftTicks;
    public float RotationRadians { get; private set; }
    public int TicksProcessed { get; private set; }
    public bool Finished { get; private set; }
    public int PlayerHits { get; private set; }
    public int LastPlayerDamage { get; private set; }

    private float _accumulator;

    public static FrostSnowballProjectile? Spawn(Main? main, Player? target,
        Vector3 origin, Vector3 velocityPxPerTick, int damage,
        string bannerSource)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) ||
            !main.IsInsideTree())
            return null;
        var snowball = new FrostSnowballProjectile
        {
            Name = "FrostSnowball109",
            Damage = damage,
            TargetPlayer = target ?? main.Player,
            BannerSource = bannerSource,
            VelocityPxPerTick = velocityPxPerTick,
        };
        main.AddChild(snowball);
        snowball.GlobalPosition = origin;
        return snowball;
    }

    public override void _Ready()
    {
        AddToGroup("frost_projectile");
        AddToGroup("boss_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_109", 1);
        if (frames.Length > 0)
        {
            AddChild(new Hd2dSprite
            {
                Name = "SnowballSprite",
                SpriteName = "Projectile_109",
                TotalFrames = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 1f,
                PixelWorldSize = SpritePixelWorldSize,
                BottomOffsetY = -frames[0].Height * SpritePixelWorldSize * 0.5f,
                AlwaysAnimate = false,
            });
        }
        else
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = HitRadius, Height = HitRadius * 2f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.82f, 0.93f, 1f),
                    Roughness = 0.5f,
                },
            });
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished || IsQueuedForDeletion()) return;
        float dt = (float)delta;
        if (dt <= 0f) return;
        _accumulator += dt * 60f;
        int steps = (int)_accumulator;
        if (steps <= 0) return;
        _accumulator -= steps;
        steps = Mathf.Min(steps, 10);
        for (int i = 0; i < steps; i++)
        {
            if (Finished || !GodotObject.IsInstanceValid(this) ||
                IsQueuedForDeletion())
                return;
            StepOneTick();
        }
    }

    private void StepOneTick()
    {
        if (Finished) return;
        TicksProcessed++;
        TimeLeftTicks--;
        if (TimeLeftTicks <= 0)
        {
            Finish();
            return;
        }
        // AI_010 for type 109: tileCollide true, velocity.Y capped to 10,
        // rotation += 0.1, no gravity branch because ai[0] is 2 and type==109.
        VelocityPxPerTick = new Vector3(
            VelocityPxPerTick.X,
            Mathf.Min(VelocityPxPerTick.Y, 10f),
            VelocityPxPerTick.Z);
        RotationRadians += RotationPerTick;
        var main = TargetPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        Vector3 step = VelocityPxPerTick * PixelWorldSize;
        Vector3 next = GlobalPosition + step;
        if (main?.Terrain != null && step.LengthSquared() > 0.00000001f)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                float dist = step.Length();
                var hit = tool.Raycast(GlobalPosition, step / dist,
                    dist + HitRadius);
                if (hit != null)
                {
                    Finish();
                    return;
                }
            }
        }
        GlobalPosition = next;
        if (TargetPlayer != null &&
            GodotObject.IsInstanceValid(TargetPlayer) &&
            !TargetPlayer.IsDead)
        {
            Vector3 center = TargetPlayer.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) <= HitRadius + 0.75f)
            {
                Vector3 dir = VelocityPxPerTick.LengthSquared() > 0.000001f
                    ? VelocityPxPerTick.Normalized()
                    : Vector3.Right;
                int damage = TargetPlayer.BannerDamage(
                    BannerSource, Damage, incoming: true);
                if (Damage > 0)
                    TargetPlayer.TakeDamage(damage, dir, Knockback,
                        DamageType.Cold);
                PlayerHits++;
                LastPlayerDamage = damage;
            }
        }
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        var main = TargetPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main != null)
        {
            VanillaDustBurst.Spawn(main, GlobalPosition, KillDustId,
                KillDustCount, 0.6f, 0.4f, 0.4f, 0.6f,
                "frost_snowball_dust");
        }
        SoundManager.PlayLegacyNamedCue(KillSoundName);
        QueueFree();
    }

    /// <summary>Deterministic runtime test hook: advance exactly N 60 Hz ticks.</summary>
    public void AdvanceForTest(int ticks)
    {
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (Finished || !GodotObject.IsInstanceValid(this) ||
                IsQueuedForDeletion())
                return;
            StepOneTick();
        }
    }
}
