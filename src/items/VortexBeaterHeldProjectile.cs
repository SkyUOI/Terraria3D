using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 615: Vortex Beater channeled held projectile
/// (aiStyle 75). Fires a Bullet-ammo shot every 5 updates while channeled and
/// every 7th volley also fires Projectile 616. The 7-frame 68x30 sheet is
/// animated and the held node follows the owner aim.
/// </summary>
public partial class VortexBeaterHeldProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = VortexBeaterCatalog.ItemId;
    public Vector3 AimDirection { get; private set; } = Vector3.Forward;
    public int LeaseTicks { get; private set; } = VortexBeaterCatalog.ChannelLeaseTicks;
    public float Ai0 { get; private set; }
    public int Ai1 { get; private set; }
    public float ForcedInitialAi0 { get; set; } = -1f;
    public int InitialAi0Offset { get; private set; }
    public int VolleysFired { get; private set; }
    public int SpecialVolleysFired { get; private set; }
    public bool Finished => _finished;

    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;
    private bool _finished;

    public override void _Ready()
    {
        AddToGroup("vortex_beater_held_projectile");
        AddToGroup("ranged_projectile");
        LeaseTicks = VortexBeaterCatalog.ChannelLeaseTicks;
        InitialAi0Offset = ForcedInitialAi0 >= 0f
            ? (int)ForcedInitialAi0
            : GD.RandRange(0, VortexBeaterCatalog.InitialAi0Count - 1) *
              VortexBeaterCatalog.InitialAi0Step;
        Ai0 = InitialAi0Offset;
        BuildVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet(VortexBeaterCatalog.HeldSpriteName,
            VortexBeaterCatalog.HeldSpriteFrames);
        if (frames.Length > 0)
        {
            int count = Mathf.Min(frames.Length, VortexBeaterCatalog.HeldSpriteFrames);
            float pixel = VortexBeaterCatalog.HeldSpritePixelWorldSize;
            _sprite = new Hd2dSprite
            {
                Name = "VortexBeaterHeldSprite",
                SpriteName = VortexBeaterCatalog.HeldSpriteName,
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
            Name = "VortexBeaterHeldLight",
            LightColor = new Color(0.45f, 0.9f, 1f),
            LightEnergy = 1.5f,
            OmniRange = 3.8f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public void RefreshChannel(Vector3 aimDirection)
    {
        if (aimDirection.LengthSquared() > 0.001f)
            AimDirection = aimDirection.Normalized();
        LeaseTicks = VortexBeaterCatalog.ChannelLeaseTicks;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) ||
            !OwnerPlayer.IsVortexBeaterSelected())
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
        AimDirection = OwnerPlayer.GetVortexBeaterAimDirection(AimDirection);
        Ai0 += 1f;
        Ai1 -= 1;
        bool fire = false;
        bool special = false;
        if (Ai1 <= 0)
        {
            Ai1 = VortexBeaterCatalog.VolleyIntervalTicks;
            fire = true;
            special = ((int)Ai0 / VortexBeaterCatalog.VolleyIntervalTicks) %
                VortexBeaterCatalog.SpecialVolleyStride == 0;
        }
        if (fire)
        {
            if (!OwnerPlayer.TryFireVortexBeaterVolley(this, special))
            {
                Finish();
                return;
            }
            VolleysFired++;
            if (special)
                SpecialVolleysFired++;
            SoundManager.PlayLegacyNamedCue(VortexBeaterCatalog.HeldVolleySound);
        }
        Vector3 anchor = OwnerPlayer.GlobalPosition +
            Vector3.Up * VortexBeaterCatalog.HeldUpOffset +
            AimDirection * VortexBeaterCatalog.HeldForwardOffset;
        GlobalPosition = anchor;
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
