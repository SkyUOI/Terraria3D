using Godot;
using Terraria3D.entities.components;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Wall of Flesh Eye (NPC 114, aiStyle 28): rides the wall at the midpoint of the
/// upper/lower half, follows the wall's advance and fires EyeLaser (Projectile 83)
/// volleys whose cadence, burst size, speed and damage increase as the wall loses life.
/// </summary>
public partial class WallOfFleshEye : BossPart
{
    public int EyeSlot { get; set; } = 1; // +1 = upper eye, -1 = lower eye
    public int EyeLasersFired { get; private set; }
    public int EyeBurstsFired { get; private set; }
    public float FireAccumulator { get; private set; }
    public int BurstRemaining { get; private set; }
    public int ShotsPerCycle { get; private set; } = 5;
    public float ShotIntervalTicks { get; private set; }

    private float _cycleTicks;
    private float _shotWaitTicks;
    private Vector3 _velocityPx;

    protected override void TickPart(float dt)
    {
        var owner = OwnerBoss;
        if (owner == null || !GodotObject.IsInstanceValid(owner) || owner.IsDead)
        {
            QueueFree();
            return;
        }
        float tickDelta = Mathf.Min(dt * 60f, 4f);
        float hpFrac = owner.WallOfFleshHealthFraction;
        bool expert = owner.PreHardExpertMode;

        // Vanilla aiStyle 28 vertical placement: midpoint between wall center and edge.
        float span = owner.WallOfFleshVerticalSpan;
        Vector3 target = owner.WallOfFleshCenter + Vector3.Up * (span * 0.25f * EyeSlot)
            + owner.WallOfFleshDirection * 5.4f;
        Vector3 delta = target - GlobalPosition;
        Vector3 desired = delta;
        float len = desired.Length();
        const float maxSpeedPx = 5f;
        if (len > 0.0001f) desired = desired / len * maxSpeedPx; else desired = Vector3.Zero;
        _velocityPx = SteerPx(_velocityPx, desired, 0.2f, tickDelta);
        Velocity = _velocityPx * (0.03125f * 60f);

        // Vanilla localAI[1] cadence: starts after 600 accumulated ticks, and faster at low wall HP.
        float increment = 1f;
        if (owner.IsWallOfFleshBelow(0.75f)) increment += 1f;
        if (owner.IsWallOfFleshBelow(0.5f)) increment += 1f;
        if (owner.IsWallOfFleshBelow(0.25f)) increment += 1f;
        if (owner.IsWallOfFleshBelow(0.1f)) increment += 2f;
        if (expert)
        {
            increment += 0.5f;
            if (owner.IsWallOfFleshBelow(0.1f)) increment += 2f;
        }
        ShotsPerCycle = 4;
        if (owner.IsWallOfFleshBelow(0.75f)) ShotsPerCycle++;
        if (owner.IsWallOfFleshBelow(0.5f)) ShotsPerCycle++;
        if (owner.IsWallOfFleshBelow(0.25f)) ShotsPerCycle += 2;
        if (owner.IsWallOfFleshBelow(0.1f)) ShotsPerCycle += 3;
        if (expert) ShotsPerCycle++;
        ShotIntervalTicks = 45f;

        if (BurstRemaining <= 0)
        {
            _cycleTicks += increment * tickDelta;
            if (_cycleTicks >= 600f)
            {
                _cycleTicks = 0f;
                // Vanilla localAI[2] enters burst mode, then fires once each 45-tick window.
                BurstRemaining = ShotsPerCycle;
                _shotWaitTicks = ShotIntervalTicks;
                EyeBurstsFired++;
            }
        }
        else
        {
            _shotWaitTicks -= tickDelta;
            if (_shotWaitTicks <= 0f)
            {
                FireEyeLaser();
                BurstRemaining--;
                _shotWaitTicks = ShotIntervalTicks;
            }
        }
    }

    private static Vector3 SteerPx(Vector3 current, Vector3 desired, float accelPerTick, float tickDelta)
    {
        Vector3 diff = desired - current;
        float maxStep = accelPerTick * tickDelta;
        if (diff.LengthSquared() <= maxStep * maxStep) return desired;
        return current + diff.Normalized() * maxStep;
    }

    private int EyeLaserClassicDamage()
    {
        var owner = OwnerBoss;
        int damage = 11;
        if (owner != null)
        {
            if (owner.IsWallOfFleshBelow(0.5f)) damage++;
            if (owner.IsWallOfFleshBelow(0.25f)) damage++;
            if (owner.IsWallOfFleshBelow(0.1f)) damage += 2;
        }
        return damage;
    }

    private float EyeLaserSpeedPx()
    {
        var owner = OwnerBoss;
        float speed = 9f;
        if (owner != null)
        {
            if (owner.IsWallOfFleshBelow(0.5f)) speed += 1f;
            if (owner.IsWallOfFleshBelow(0.25f)) speed += 1f;
            if (owner.IsWallOfFleshBelow(0.1f)) speed += 2f;
        }
        return speed;
    }

    private void FireEyeLaser()
    {
        var owner = OwnerBoss;
        var main = MainScene;
        if (owner == null || main?.SpawnManager == null || owner.Player == null ||
            !GodotObject.IsInstanceValid(owner.Player) || main.Network?.IsClient == true)
            return;
        Vector3 origin = GlobalPosition;
        Vector3 target = owner.Player.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 dir = target - origin;
        if (dir.LengthSquared() < 0.001f) dir = owner.WallOfFleshDirection;
        dir = dir.Normalized();
        int damage = ScaleDifficultyDamage(EyeLaserClassicDamage());
        main.SpawnManager.SpawnHostileProjectile(origin, dir * (EyeLaserSpeedPx() * 1.875f),
            new Color(1f, 0.24f, 0.18f), damage, 0.34f, 5f, owner.Player,
            "Projectile_83", 1, 0.03125f, 8f, false);
        EyeLasersFired++;
    }

    /// <summary>Force an immediate EyeLaser burst for tests/showcase.</summary>
    public void ForceFireBurst(int count = 1)
    {
        EyeBurstsFired++;
        for (int i = 0; i < System.Math.Max(1, count); i++)
            FireEyeLaser();
    }
}

/// <summary>
/// The Hungry (NPC 115, aiStyle 29): wall-anchored piranha plant that stretches toward
/// the player up to a life-dependent leash range. Its bite damage and defense step up
/// as the wall drops below 75% / 50% HP; Classic keeps the vanilla 300/500/700 px
/// leash while Expert extends acceleration/damage from wall health.
/// </summary>
public partial class WallOfFleshHungry : BossPart
{
    public float SlotOffset { get; set; } = 0.0f; // -0.05 .. 0.45 along wall vertical span
    public float HitStunTicks { get; private set; }
    public float LeashPixels { get; private set; } = 300f;
    public int Bites { get; private set; }

    private Vector3 _velocityPx;
    private float _attackTimer;
    private float _leashJitter = 0.95f;

    public override void _Ready()
    {
        base._Ready();
        _leashJitter = 0.88f + (float)GD.RandRange(0.0, 0.42);
    }

    protected override void TickPart(float dt)
    {
        var owner = OwnerBoss;
        if (owner == null || !GodotObject.IsInstanceValid(owner) || owner.IsDead)
        {
            QueueFree();
            return;
        }
        float tickDelta = Mathf.Min(dt * 60f, 4f);
        bool expert = owner.PreHardExpertMode;
        float wallFrac = owner.WallOfFleshHealthFraction;
        bool belowHalf = wallFrac < 0.5f;
        bool belowThreeQuarter = wallFrac < 0.75f;

        // Vanilla defensive/damage steps for NPC 115.
        if (Health != null)
        {
            // Vanilla aiStyle 29: 20 defense below 75% / 30 below 50%, but Expert resets
            // Hungry defense to its scaled base (10 + 6 = 16) every tick.
            int def = 10 + (expert ? 6 : 0);
            if (!expert)
            {
                if (belowHalf) def = 30;
                else if (belowThreeQuarter) def = 20;
            }
            Health.Defense = def;
        }
        int classicDamage = belowHalf ? 60 : belowThreeQuarter ? 45 : 30;
        int scaledDamage = ScaleDifficultyDamage(classicDamage);
        ContactDamage = scaledDamage;

        float accel = 0.1f;
        float leash = 300f;
        if (belowHalf)
        {
            if (!expert) leash = 700f;
            else accel += 0.066f;
        }
        else if (belowThreeQuarter)
        {
            if (!expert) leash = 500f;
            else accel += 0.033f;
        }
        if (expert)
        {
            // Per-Hungry speed variation in vanilla is based on whoAmI % 4 / % 3.
            leash *= _leashJitter;
            if (wallFrac < 0.75f) accel += 0.05f;
            if (wallFrac < 0.5f) accel += 0.05f;
            if (wallFrac < 0.25f) accel += 0.05f;
            if (wallFrac < 0.1f) accel += 0.1f;
            leash *= 0.75f;
        }
        _attackTimer += tickDelta;
        if (_attackTimer > 100f)
        {
            // Vanilla ai[2] > 100 stretch multiplier; resets after 200.
            leash *= 1.3f;
            if (_attackTimer > 200f) _attackTimer = 0f;
        }
        LeashPixels = leash;

        // Anchor rides the wall plane at ai[0] fraction of the wall's vertical draw span.
        Vector3 spanUp = Vector3.Up;
        float span = owner.WallOfFleshVerticalSpan;
        Vector3 anchor = owner.WallOfFleshCenter + spanUp * ((SlotOffset - 0.5f) * span)
            + owner.WallOfFleshDirection * 5.8f;

        Vector3 toPlayer = owner.Player != null && GodotObject.IsInstanceValid(owner.Player)
            ? owner.Player.GlobalPosition + Vector3.Up * 0.7f - anchor
            : -owner.WallOfFleshDirection;
        float dist = toPlayer.Length();
        float leashMeters = leash * 0.03125f;
        Vector3 desiredPos = dist > leashMeters && dist > 0.001f
            ? anchor + toPlayer / dist * leashMeters
            : anchor + toPlayer;

        if (HitStunTicks > 0f)
        {
            HitStunTicks = Mathf.Max(0f, HitStunTicks - tickDelta);
            _velocityPx *= Mathf.Pow(0.9f, tickDelta);
            Velocity = _velocityPx * (0.03125f * 60f);
            return;
        }

        float maxSpeed = 4f;
        if (expert)
        {
            float bonus = 1.5f;
            if (belowThreeQuarter) bonus += 0.7f;
            if (belowHalf) bonus += 0.7f;
            if (wallFrac < 0.25f) bonus += 0.9f;
            if (wallFrac < 0.1f) bonus += 0.9f;
            bonus = bonus * 1.25f + 0.3f;
            maxSpeed += bonus * 0.35f;
        }
        Vector3 delta = desiredPos - GlobalPosition;
        Vector3 desired = delta;
        float len = desired.Length();
        if (len > 0.0001f) desired = desired / len * maxSpeed; else desired = Vector3.Zero;
        Vector3 diff = desired - _velocityPx;
        float maxStep = accel * tickDelta;
        _velocityPx = diff.LengthSquared() <= maxStep * maxStep ? desired : _velocityPx + diff.Normalized() * maxStep;
        Velocity = _velocityPx * (0.03125f * 60f);
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        // Vanilla: justHit sets ai[1] = 10 (brief stun/recoil before resuming the stretch).
        HitStunTicks = 10f;
        _velocityPx = -knockbackDir * 1.5f;
    }

    public override void OnDeath()
    {
        // Vanilla NPC.HitEffect(115): The Hungry spawns NPC 116 (The Hungry II) on death.
        var owner = OwnerBoss;
        if (owner != null && GodotObject.IsInstanceValid(owner) && owner.TypeId == "WallOfFlesh")
        {
            var main = MainScene;
            if (main?.SpawnManager != null && main.Network?.IsClient != true)
            {
                main.SpawnManager.SpawnMinion("TheHungryII", GlobalPosition);
                owner.NotifyWallOfFleshHungryII();
            }
        }
        base.OnDeath();
    }
}
