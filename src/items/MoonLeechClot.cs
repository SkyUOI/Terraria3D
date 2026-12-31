using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Moon Leech Clot (projectile 456 + NPC 401 visual): homes toward the player,
/// applies Moon Bite (buff 145, 840 ticks Classic / 960 Expert) and then drains back to
/// the Moon Lord's Head over 90 ticks (1.5 s), healing living parts up to 1000 total HP.
/// </summary>
public partial class MoonLeechClot : BossHazardProjectile
{
    public const int HealAmount = 1000;
    public const float DrainSeconds = 1.5f;
    public const float CatchRadius = 1.25f;

    public Boss? OwnerBoss { get; set; }
    public MoonLordPart? HeadPart { get; set; }
    public bool HasLatched { get; private set; }
    public int HealedAfterDrain { get; private set; }
    public float DrainRemainingSeconds => _drainTimer;

    private Hd2dSprite? _leechSprite;
    private Hd2dSprite? _clotSprite;
    private Vector3 _drainStart;
    private float _drainTimer;
    private float _age;

    public override void _Ready()
    {
        AddToGroup("boss_projectile");
        var leechFrames = Hd2dSprite.GetOrBuildSheet("Projectile_456", 4);
        if (leechFrames.Length > 0)
        {
            _leechSprite = new Hd2dSprite
            {
                Name = "LeechSprite",
                SpriteName = "Projectile_456",
                TotalFrames = 4,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 4,
                AnimationFps = 10f,
                PixelWorldSize = 0.035f,
                BottomOffsetY = -leechFrames[0].Height * 0.035f * 0.5f,
                AlwaysAnimate = true,
            };
            AddChild(_leechSprite);
        }
        var clotFrames = Hd2dSprite.GetOrBuildSheet("NPC_401", 1);
        if (clotFrames.Length > 0)
        {
            _clotSprite = new Hd2dSprite
            {
                Name = "ClotSprite",
                SpriteName = "NPC_401",
                TotalFrames = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.045f,
                BottomOffsetY = -clotFrames[0].Height * 0.045f * 0.5f,
                AlwaysAnimate = false,
                Visible = false,
            };
            AddChild(_clotSprite);
            Terraria3D.entities.enemies.EnemyModel3D.TryAttachCenteredModel(
                _clotSprite, "MoonLordLeechBlob");
        }
        AddChild(new OmniLight3D
        {
            LightColor = new Color(0.45f, 1f, 0.75f),
            LightEnergy = 1.8f,
            OmniRange = 5.0f,
            ShadowEnabled = false,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_age >= LifeSeconds)
        {
            QueueFree();
            return;
        }
        if (IsNetworkProxy)
        {
            GlobalPosition += Velocity * dt;
            return;
        }
        if (OwnerBoss == null || !GodotObject.IsInstanceValid(OwnerBoss) || OwnerBoss.IsDead ||
            HeadPart == null || !GodotObject.IsInstanceValid(HeadPart) || OwnerBoss.MoonLordDeathStarted)
        {
            QueueFree();
            return;
        }
        var target = TargetPlayer;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
        {
            QueueFree();
            return;
        }

        if (!HasLatched)
        {
            Vector3 toPlayer = target.GlobalPosition + Vector3.Up * 0.8f - GlobalPosition;
            float dist = toPlayer.Length();
            if (dist <= CatchRadius)
            {
                Latch(target);
                return;
            }
            float speed = Mathf.Min(9.5f, dist * 3.2f);
            Vector3 desired = dist > 0.001f ? toPlayer.Normalized() * speed : Vector3.Zero;
            Velocity = Velocity.Lerp(desired, Mathf.Clamp(dt * 10f, 0f, 1f));
            GlobalPosition += Velocity * dt;
            return;
        }

        // Latched: vanilla NPC 401 interpolates from the player to the Head mouth over 90 ticks.
        _drainTimer -= dt;
        float progress = 1f - Mathf.Clamp(_drainTimer / DrainSeconds, 0f, 1f);
        Vector3 headAnchor = HeadPart.GlobalPosition + Vector3.Down * 0.6f;
        GlobalPosition = _drainStart.Lerp(headAnchor, Mathf.SmoothStep(0f, 1f, progress));
        if (_drainTimer <= 0f)
        {
            HealedAfterDrain = OwnerBoss.HealMoonLordParts(HealAmount);
            QueueFree();
        }
    }

    private void Latch(Player target)
    {
        HasLatched = true;
        _drainStart = GlobalPosition;
        _drainTimer = DrainSeconds;
        Velocity = Vector3.Zero;
        string difficulty = (GetTree()?.CurrentScene as Main)?.WorldDifficulty ?? "Classic";
        bool expert = difficulty is "Expert" or "Master" or "Legendary";
        target.ApplyMoonBite(expert);
        if (_leechSprite != null) _leechSprite.Visible = false;
        if (_clotSprite != null) _clotSprite.Visible = true;
    }
}
