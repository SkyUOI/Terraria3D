using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 630: Phantasm's channeled held bow (aiStyle 75).
/// Fires four arrow projectiles every 24/22/20/18 updates as ai[0] crosses
/// 40/80/120, marks the owner's phantasmTime window each tick, and keeps the
/// channel alive only while Phantasm remains selected and Arrow ammo exists.
/// </summary>
public partial class PhantasmHeldProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = PhantasmCatalog.ItemId;
    public Vector3 AimDirection { get; private set; } = Vector3.Forward;
    public int LeaseTicks { get; private set; } = PhantasmCatalog.ChannelLeaseTicks;
    public float Ai0 { get; private set; }
    public float Ai1 { get; private set; }
    public int VolleysFired { get; private set; }
    public int ArrowsFired { get; private set; }
    public bool Finished => _finished;

    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;
    private bool _finished;

    public override void _Ready()
    {
        AddToGroup("phantasm_held_projectile");
        AddToGroup("ranged_projectile");
        LeaseTicks = PhantasmCatalog.ChannelLeaseTicks;
        BuildVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet(PhantasmCatalog.HeldSpriteName,
            PhantasmCatalog.HeldSpriteFrames);
        if (frames.Length > 0)
        {
            int count = Mathf.Min(frames.Length, PhantasmCatalog.HeldSpriteFrames);
            float pixel = PhantasmCatalog.HeldSpritePixelWorldSize;
            _sprite = new Hd2dSprite
            {
                Name = "PhantasmHeldSprite",
                SpriteName = PhantasmCatalog.HeldSpriteName,
                TotalFrames = count,
                SheetColumns = 1,
                SheetRows = Mathf.Max(1, count),
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = count > 1 ? count : 0,
                AnimationFps = 12f,
                PixelWorldSize = pixel,
                BottomOffsetY = -frames[0].Height * pixel * 0.5f,
                AlwaysAnimate = count > 1,
            };
            AddChild(_sprite);
        }
        _light = new OmniLight3D
        {
            Name = "PhantasmHeldLight",
            LightColor = PhantasmCatalog.HeldLightColor,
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
        LeaseTicks = PhantasmCatalog.ChannelLeaseTicks;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) ||
            !OwnerPlayer.IsPhantasmSelected())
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

        AimDirection = OwnerPlayer.GetPhantasmAimDirection(AimDirection);

        // AI_075 / type 630: increment ai[0], rank thresholds 40/80/120, fire
        // when ai[1] counts down to zero, then reset ai[1] to 24 - 2*rank.
        Ai0 += 1f;
        bool shouldFire = false;
        Ai1 -= 1f;
        if (Ai1 <= 0f)
        {
            Ai1 = PhantasmCatalog.VolleyIntervalForAi0(Ai0);
            shouldFire = true;
        }

        // Projectile.cs type 630 unconditionally sets player.phantasmTime = 2
        // every update while active.
        OwnerPlayer.NotifyPhantasmChannelTick();

        if (shouldFire)
        {
            if (!OwnerPlayer.CanPhantasmChannelShoot())
            {
                Finish();
                return;
            }
            int fired = OwnerPlayer.TryFirePhantasmVolley(this);
            if (fired <= 0)
            {
                Finish();
                return;
            }
            VolleysFired++;
            ArrowsFired += fired;
            // Vanilla suppresses the first held-projectile Item5 because the item
            // use itself already played Item5 at ai[0] == 1.
            if (Ai0 > 1f)
                SoundManager.PlayLegacyNamedCue(PhantasmCatalog.UseSound);
        }

        GlobalPosition = OwnerPlayer.GetPhantasmHeldAnchor(AimDirection);
        if (_light != null)
            _light.LightColor = PhantasmCatalog.HeldLightColor;
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
