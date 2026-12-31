using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Piranha Gun projectile (vanilla Projectile 190, aiStyle 39): homes toward the
/// nearest hostile at 16 px/tick, latches within 16 px, deals damage on a 14-tick
/// local immunity cadence with Hemorrhage 4-6s, can re-target when its prey dies or
/// leaves 1500 px, and returns to the owner at 20 px/tick when the channel ends.
/// </summary>
public partial class PiranhaProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "PiranhaGun";
    public int Damage { get; set; } = 40;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 1f;
    public DamageType Kind { get; set; } = DamageType.Ranged;
    public Vector3 Velocity { get; set; }

    public int ProjectileId => SpecialGunCatalog.PiranhaProjectileId;
    public string SpriteName => "Projectile_190";
    public int SpriteFrames => 4;
    public bool Returning { get; private set; }
    public bool Finished => _finished;
    public int HitCount { get; private set; }
    public int RetargetCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public string LastAppliedBuffId { get; private set; } = "";
    public float LastAppliedBuffSeconds { get; private set; }
    public float AgeSeconds => _age;
    public float LifeSeconds => SpecialGunCatalog.PiranhaTimeLeftUpdates /
        SpecialGunCatalog.TicksPerSecond;
    public bool IsLatched => _target != null && GodotObject.IsInstanceValid(_target) &&
        !_target.IsDead && !_target.IsQueuedForDeletion() && _latched;
    public Entity? Target => _target;

    private Entity? _target;
    private Vector3 _latchedOffset;
    private bool _latched;
    private float _localHitCooldown;
    private float _age;
    private bool _finished;

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("special_gun_projectile");
        AddToGroup("piranha_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_190", 4);
        if (frames.Length > 0)
        {
            AddChild(new Hd2dSprite
            {
                Name = "PiranhaSprite",
                SpriteName = "Projectile_190",
                TotalFrames = 4,
                SheetColumns = 1,
                SheetRows = 4,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 4,
                AnimationFps = 15f,
                PixelWorldSize = 0.033f,
                BottomOffsetY = -frames[0].Height * 0.033f * 0.5f,
                AlwaysAnimate = true,
            });
        }
        else
        {
            AddChild(new MeshInstance3D
            {
                Name = "PiranhaFallback",
                Mesh = new SphereMesh { Radius = 0.35f, Height = 0.7f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.35f, 0.82f, 0.66f),
                    EmissionEnabled = true,
                    Emission = new Color(0.35f, 0.82f, 0.66f),
                    EmissionEnergyMultiplier = 1.8f,
                },
            });
        }
        AddChild(new OmniLight3D
        {
            Name = "PiranhaLight",
            LightColor = new Color(0.4f, 0.95f, 0.8f),
            LightEnergy = 1.0f,
            OmniRange = 3.2f,
            ShadowEnabled = false,
        });
        _latchedOffset = new Vector3((GD.Randf() - 0.5f) * 0.35f, (GD.Randf() - 0.5f) * 0.25f,
            (GD.Randf() - 0.5f) * 0.35f);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        float dt = (float)delta;
        _age += dt;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) || OwnerPlayer.IsDead)
        {
            Finish();
            return;
        }
        if (_age >= LifeSeconds)
        {
            Finish();
            return;
        }
        float playerDistance = OwnerPlayer.GlobalPosition.DistanceTo(GlobalPosition);
        if (playerDistance > WorldFromPx(SpecialGunCatalog.PiranhaKillDistancePx))
        {
            Finish();
            return;
        }
        bool channelActive = OwnerPlayer.PiranhaChannelActive &&
            OwnerPlayer.Inventory.SelectedItem?.ItemId == "PiranhaGun";
        if (!channelActive)
            Returning = true;
        if (Returning)
        {
            MoveReturn(dt);
            return;
        }
        if (_target != null && (!GodotObject.IsInstanceValid(_target) || _target.IsDead ||
            _target.IsQueuedForDeletion()))
        {
            Detach();
        }
        if (_target != null)
        {
            Vector3 targetCenter = _target.GlobalPosition + Vector3.Up * 0.7f;
            float targetOwnerDistance = OwnerPlayer.GlobalPosition.DistanceTo(targetCenter);
            if (targetOwnerDistance > WorldFromPx(SpecialGunCatalog.PiranhaTargetRangePx))
                Detach();
        }
        if (_target == null)
        {
            AcquireTarget();
            if (_target != null)
                RetargetCount++;
        }
        if (_target == null)
        {
            if (playerDistance > WorldFromPx(700f))
            {
                Returning = true;
                MoveReturn(dt);
                return;
            }
            GlobalPosition += Velocity * dt;
            return;
        }
        Vector3 center = _target.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 toTarget = center - GlobalPosition;
        float distance = toTarget.Length();
        float attachDistance = WorldFromPx(SpecialGunCatalog.PiranhaAttachDistancePx);
        if (!_latched)
        {
            if (distance <= attachDistance)
            {
                _latched = true;
                GlobalPosition = center + _latchedOffset;
                Velocity = Vector3.Zero;
                _localHitCooldown = 0f;
            }
            else
            {
                float speed = PxPerTickToWorldPerSec(SpecialGunCatalog.PiranhaHomingSpeedPxPerTick);
                Velocity = toTarget / distance * speed;
                GlobalPosition += Velocity * dt;
                return;
            }
        }
        if (_latched)
        {
            GlobalPosition = center + _latchedOffset;
            Velocity = Vector3.Zero;
            _localHitCooldown -= dt;
            if (_localHitCooldown <= 0f)
            {
                DealLatchedHit(_target);
                _localHitCooldown = SpecialGunCatalog.PiranhaLocalImmunityTicks /
                    SpecialGunCatalog.TicksPerSecond;
            }
        }
    }

    private void AcquireTarget()
    {
        if (OwnerPlayer == null) return;
        float maxRange = WorldFromPx(SpecialGunCatalog.PiranhaSeekRangePx);
        Entity? best = null;
        float bestDistance = float.MaxValue;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity.IsDead || entity.IsQueuedForDeletion()) continue;
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 delta = center - GlobalPosition;
            float manhattan = Mathf.Abs(delta.X) + Mathf.Abs(delta.Y) + Mathf.Abs(delta.Z);
            if (manhattan > maxRange) continue;
            float distance = delta.Length();
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = entity;
            }
        }
        if (best != null)
            _target = best;
    }

    private void DealLatchedHit(Entity target)
    {
        Vector3 dir = Vector3.Forward;
        int before = target.Health?.CurrentHealth ?? 0;
        target.ReceiveDamage(Damage, dir, Knockback, Kind, playerAttack: true,
            respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
            armorPenetration: ArmorPenetration);
        int after = target.Health?.CurrentHealth ?? 0;
        if (after < before)
        {
            HitCount++;
            LastHitDamage = before - after;
        }
        float seconds = (float)GD.RandRange(SpecialGunCatalog.PiranhaBuffMinSeconds,
            SpecialGunCatalog.PiranhaBuffMaxSeconds);
        target.ApplyEntityDebuff("Hemorrhage", seconds);
        LastAppliedBuffId = "Hemorrhage";
        LastAppliedBuffSeconds = seconds;
    }

    private void Detach()
    {
        _target = null;
        _latched = false;
        _localHitCooldown = 0f;
    }

    private void MoveReturn(float dt)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        Vector3 toOwner = OwnerPlayer.GlobalPosition + Vector3.Up * 0.9f - GlobalPosition;
        float distance = toOwner.Length();
        if (distance <= WorldFromPx(SpecialGunCatalog.PiranhaReturnKillDistancePx))
        {
            Finish();
            return;
        }
        Velocity = toOwner / distance *
            PxPerTickToWorldPerSec(SpecialGunCatalog.PiranhaReturnSpeedPxPerTick);
        GlobalPosition += Velocity * dt;
    }

    private static float WorldFromPx(float pixels) =>
        pixels * SpecialGunCatalog.WorldUnitsPerPixel;

    private static float PxPerTickToWorldPerSec(float pixelsPerTick) =>
        SpecialGunCatalog.PxPerTickToWorldPerSec(pixelsPerTick, 1);

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
