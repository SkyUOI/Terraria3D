using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 714: channeled Celebration Mk2 held projectile (aiStyle75).
/// Fires one rocket volley every 8 updates while held; the 50% item ammo save
/// happens in Player.PickAmmo for item 3930.
/// </summary>
public partial class CelebrationHeldProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "Celeb2";
    public Vector3 AimDirection { get; private set; } = Vector3.Forward;
    public int ForcedModeOverride { get; private set; } = -1;
    public int LeaseTicks { get; private set; } = FestiveLauncherCatalog.CelebrationChannelLeaseTicks;
    public float Ai0 { get; private set; }
    public float Ai1 { get; private set; }
    public int VolleysFired { get; private set; }
    public bool Finished => _finished;

    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;
    private bool _finished;

    public override void _Ready()
    {
        AddToGroup("celebration_held_projectile");
        AddToGroup("ranged_projectile");
        LeaseTicks = FestiveLauncherCatalog.CelebrationChannelLeaseTicks;
        BuildVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_714",
            FestiveLauncherCatalog.CelebrationHeldProjectileSpriteFrames);
        if (frames.Length > 0)
        {
            int count = Mathf.Min(frames.Length,
                FestiveLauncherCatalog.CelebrationHeldProjectileSpriteFrames);
            float pixel = 0.035f;
            _sprite = new Hd2dSprite
            {
                Name = "CelebrationHeldSprite",
                SpriteName = "Projectile_714",
                TotalFrames = count,
                SheetColumns = 1,
                SheetRows = Mathf.Max(1, count),
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = count > 1 ? count : 0,
                AnimationFps = 14f,
                PixelWorldSize = pixel,
                BottomOffsetY = -frames[0].Height * pixel * 0.5f,
                AlwaysAnimate = count > 1,
            };
            AddChild(_sprite);
        }
        _light = new OmniLight3D
        {
            Name = "CelebrationHeldLight",
            LightColor = new Color(1f, 0.45f, 0.75f),
            LightEnergy = 1.6f,
            OmniRange = 4.0f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public void RefreshChannel(Vector3 aimDirection, int forcedModeOverride)
    {
        if (aimDirection.LengthSquared() > 0.001f)
            AimDirection = aimDirection.Normalized();
        ForcedModeOverride = forcedModeOverride;
        LeaseTicks = FestiveLauncherCatalog.CelebrationChannelLeaseTicks;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) ||
            !OwnerPlayer.IsCelebrationMk2Selected())
        {
            Finish();
            return;
        }
        LeaseTicks--;
        if (LeaseTicks <= 0)
        {
            Finish();
            return;
        }
        Ai0 += 1f;
        Ai1 -= 1f;
        if (Ai1 <= 0f)
        {
            Ai1 = FestiveLauncherCatalog.CelebrationVolleyIntervalTicks;
            int computedMode = ((int)Ai0 / FestiveLauncherCatalog.CelebrationVolleyIntervalTicks) %
                FestiveLauncherCatalog.CelebrationModeCount;
            int mode = ForcedModeOverride >= 0
                ? ForcedModeOverride % FestiveLauncherCatalog.CelebrationModeCount
                : computedMode;
            if (!OwnerPlayer.TryFireCelebrationVolley(this, mode))
            {
                Finish();
                return;
            }
            VolleysFired++;
        }
        Vector3 anchor = OwnerPlayer.GlobalPosition + Vector3.Up * 1.55f +
            AimDirection * 0.85f;
        GlobalPosition = anchor;
        if (_light != null)
            _light.LightColor = FestiveLauncherCatalog.GetCelebrationColor(
                ForcedModeOverride >= 0
                    ? ForcedModeOverride % FestiveLauncherCatalog.CelebrationModeCount
                    : ((int)Ai0 / FestiveLauncherCatalog.CelebrationVolleyIntervalTicks) %
                      FestiveLauncherCatalog.CelebrationModeCount);
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
