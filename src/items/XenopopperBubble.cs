using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Xenopopper bubble (vanilla Projectile 444, item 2797): drifts out in a fan, steers toward
/// the aimed direction while slowing (aiStyle 78: 0.05 rad/tick rotation and 0.96 drag) and
/// after 60 ticks bursts into a ranged bullet travelling at the weapon's shoot speed.
/// The bubble itself never deals contact damage.
/// </summary>
public partial class XenopopperBubble : Node3D
{
    public const float VanillaLifetimeTicks = 60f;
    public const float VanillaLifetimeSeconds = VanillaLifetimeTicks / 60f;
    public Player? OwnerPlayer { get; set; }
    public Vector3 Velocity { get; set; }
    public Vector3 AimDirection { get; set; } = Vector3.Forward;
    public int Damage { get; set; } = 45;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float BulletSpeed { get; set; } = 12f * 0.03125f * 60f;
    public int AmmoProjectileId { get; set; }
    public string AmmoSourceItemId { get; set; } = "Xenopopper";
    public float Knockback { get; set; } = 3f;
    public float LifeSeconds { get; set; } = VanillaLifetimeSeconds;
    public int BulletsFired { get; private set; }
    public string SpriteName => "Projectile_444";
    public int SpriteFrames => 1;

    private float _age;
    private bool _burst;
    private Hd2dSprite? _sprite;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("martian_gear_projectile");
        AddToGroup("xenopopper_bubble");
        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, 1);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "XenopopperBubbleSprite",
                SpriteName = SpriteName,
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = 0.04f,
                BottomOffsetY = -frames[0].Height * 0.04f * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
        }
        AddChild(new OmniLight3D
        {
            Name = "XenopopperBubbleLight",
            LightColor = new Color(0.45f, 0.92f, 1f),
            LightEnergy = 1.2f,
            OmniRange = 3.2f,
            ShadowEnabled = false,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_burst) return;
        float dt = (float)delta;
        _age += dt;
        float tickFactor = dt * 60f;

        // aiStyle 78: rotate velocity toward the stored aim direction and apply 0.96 drag.
        Vector3 aimFlat = new(AimDirection.X, 0f, AimDirection.Z);
        if (aimFlat.LengthSquared() > 0.0001f)
        {
            aimFlat = aimFlat.Normalized();
            Vector3 velFlat = new(Velocity.X, 0f, Velocity.Z);
            float speed = velFlat.Length();
            if (speed > 0.001f)
            {
                float currentAngle = Mathf.Atan2(velFlat.Z, velFlat.X);
                float aimAngle = Mathf.Atan2(aimFlat.Z, aimFlat.X);
                float deltaAngle = Mathf.Wrap(aimAngle - currentAngle, -Mathf.Pi, Mathf.Pi);
                float rotated = currentAngle + deltaAngle * Mathf.Clamp(0.05f * tickFactor, 0f, 1f);
                speed *= Mathf.Pow(0.96f, tickFactor);
                Velocity = new Vector3(Mathf.Cos(rotated) * speed, 0f, Mathf.Sin(rotated) * speed);
            }
        }
        GlobalPosition += Velocity * dt;
        if (_sprite != null)
        {
            float pulse = 0.92f + Mathf.Sin(_age * 22f) * 0.08f;
            _sprite.Scale = Vector3.One * pulse;
        }
        if (_age >= LifeSeconds)
            Burst();
    }

    /// <summary>Fire the carried bullet toward the current aim direction.</summary>
    public void Burst()
    {
        if (_burst) return;
        _burst = true;
        Node? parent = GetParent();
        if (parent == null)
        {
            QueueFree();
            return;
        }
        Vector3 dir = AimDirection;
        if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        if (AmmoProjectileId > 0 && OwnerPlayer != null &&
            GodotObject.IsInstanceValid(OwnerPlayer))
        {
            // Vanilla Projectile 444 stores projToShoot in localAI[0] and speed in
            // localAI[1]; on burst it spawns that ammo projectile toward the aim.
            OwnerPlayer.SpawnSpecialAmmoProjectileWithStats(AmmoProjectileId,
                string.IsNullOrEmpty(AmmoSourceItemId) ? "Xenopopper" : AmmoSourceItemId,
                Damage, CritChance, Knockback, dir * BulletSpeed, GlobalPosition,
                ArmorPenetration);
        }
        else
        {
            var bullet = new GunProjectile
            {
                Name = "XenopopperBullet",
                Position = GlobalPosition,
                Velocity = dir * BulletSpeed,
                Damage = Damage,
                Crit = Crit,
                CritChance = CritChance,
                ApplyDamageVariance = ApplyDamageVariance,
                ArmorPenetration = ArmorPenetration,
                OwnerPlayer = OwnerPlayer,
                Kind = DamageType.Ranged,
                PierceRemaining = 1,
                Knockback = Knockback,
                BoltColor = new Color(0.45f, 0.95f, 1f),
                LifeSeconds = 1.8f,
            };
            parent.AddChild(bullet);
            bullet.GlobalPosition = GlobalPosition;
        }
        BulletsFired = 1;
        SoundManager.PlayLegacyNamedCue("Item_96");
        QueueFree();
    }
}
