using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Independent Skeletron Prime arm:
/// - NPC 128 PrimeCannon (aiStyle 35): orbits head-right/above, fires mortar BombSkeletronPrime (102).
/// - NPC 129 PrimeSaw (aiStyle 33): orbits head-left/below, rises and charges at 22 px/tick.
/// - NPC 130 PrimeVice (aiStyle 34): orbits head-right/below, dives and horizontal sweeps.
/// - NPC 131 PrimeLaser (aiStyle 36): orbits head-left/above, fires DeathLaser (100).
/// </summary>
public partial class PrimeArm : BossPart
{
    public string ArmKind { get; set; } = "Cannon";
    public int ArmIndex { get; set; }
    public int Side { get; set; } = -1;

    private const float Px = Boss.MidPixelMeters;
    private const float Mps = Boss.MidMetersPerPxTick;

    private Vector3 _velPx;
    private int _armAi2;       // vanilla arm state
    private float _armAi3;     // orbit timer / dive counter
    private float _localAi0;   // attack timer

    public int ArmState => _armAi2;
    public float ArmStateTimer => _armAi3;
    public float ArmAttackTimer => _localAi0;
    public Vector3 ArmVelocityPx => _velPx;
    public int ArmProjectilesFired { get; private set; }
    public int ArmDives { get; private set; }

    /// <summary>Test/showcase hook: place the arm directly in a vanilla arm state.</summary>
    public void ForceStateForTest(int state)
    {
        _armAi2 = state;
        _armAi3 = 0f;
        _localAi0 = 0f;
    }

    private Vector3 HeadCenter => OwnerBoss!.GlobalPosition;

    private Vector3 ArmPlayerCenter =>
        (OwnerBoss?.Player ?? Player) is { } p && GodotObject.IsInstanceValid(p)
            ? p.GlobalPosition + Vector3.Up * 0.75f
            : HeadCenter;

    private Vector3 OrbitTarget()
    {
        bool spinning = OwnerBoss?.SkeletronPrimeHeadState != 0;
        return ArmKind switch
        {
            "Cannon" => HeadCenter + new Vector3((spinning ? 120f : 180f) * Px, (spinning ? 125f : 175f) * Px, 0f),
            "Saw" => HeadCenter + new Vector3(-125f * Px, -265f * Px, 0f),
            "Vice" => HeadCenter + new Vector3(125f * Px, -240f * Px, 0f),
            _ => HeadCenter + new Vector3(-(spinning ? 120f : 180f) * Px, 125f * Px, 0f),
        };
    }

    private Vector3 RestAnchor() => ArmKind switch
    {
        "Cannon" or "Vice" => HeadCenter + new Vector3(200f * Px, -179f * Px, 0f),
        _ => HeadCenter + new Vector3(-200f * Px, -179f * Px, 0f),
    };

    private static float SteerAxis(float current, float desired, float accel, float td)
    {
        if (current < desired)
        {
            current += accel * td;
            if (current < 0f && desired > 0f) current += accel * td;
        }
        else if (current > desired)
        {
            current -= accel * td;
            if (current > 0f && desired < 0f) current -= accel * td;
        }
        return current;
    }

    private void SteerVector(Vector3 desired, float accel, float td)
    {
        _velPx = new Vector3(
            SteerAxis(_velPx.X, desired.X, accel, td),
            SteerAxis(_velPx.Y, desired.Y, accel, td),
            SteerAxis(_velPx.Z, desired.Z, accel, td));
    }

    private void Approach(Vector3 targetWorld, float maxSpeedPx, float accelPx, float td)
    {
        Vector3 deltaPx = (targetWorld - GlobalPosition) / Px;
        Vector3 desired = deltaPx * 0.06f;
        if (desired.Length() > maxSpeedPx) desired = desired.Normalized() * maxSpeedPx;
        SteerVector(desired, accelPx, td);
        float len = _velPx.Length();
        if (len > maxSpeedPx && len > 0.001f) _velPx = _velPx / len * maxSpeedPx;
    }

    private void ChasePlayer(float speedPx, float accelPx, float td)
    {
        Vector3 deltaPx = (ArmPlayerCenter - GlobalPosition) / Px;
        Vector3 desired = deltaPx.LengthSquared() > 0.0001f
            ? deltaPx.Normalized() * speedPx
            : Vector3.Zero;
        SteerVector(desired, accelPx, td);
        float len = _velPx.Length();
        if (len > speedPx && len > 0.001f) _velPx = _velPx / len * speedPx;
    }

    private void TickReturnToHead(float td)
    {
        Vector3 deltaPx = (HeadCenter - GlobalPosition) / Px;
        Vector3 desired = deltaPx.LengthSquared() > 0.0001f
            ? deltaPx.Normalized() * 12f
            : Vector3.Zero;
        SteerVector(desired, 0.5f, td);
        float len = _velPx.Length();
        if (len > 12f && len > 0.001f) _velPx = _velPx / len * 12f;
    }

    protected override void TickPart(float dt)
    {
        if (OwnerBoss == null) return;
        var player = OwnerBoss.Player ?? Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        float td = Mathf.Min(dt * 60f, 4f);
        bool spinningHead = OwnerBoss.SkeletronPrimeHeadState != 0;
        switch (ArmKind)
        {
            case "Cannon": TickCannon(td, spinningHead); break;
            case "Saw": TickSaw(td, spinningHead); break;
            case "Vice": TickVice(td, spinningHead); break;
            default: TickLaser(td, spinningHead); break;
        }
        Velocity = _velPx * Mps;
    }

    // ===== Cannon (NPC 128, aiStyle 35) =====
    private void TickCannon(float td, bool spinningHead)
    {
        if (_armAi2 == 0)
        {
            if (spinningHead)
            {
                _localAi0 += 2f * td;
                Approach(OrbitTarget(), 8f, 0.2f, td);
            }
            else
            {
                Approach(OrbitTarget(), 8f, 0.25f, td);
            }
            _armAi3 += td;
            if (_armAi3 >= 1100f)
            {
                _localAi0 = 0f;
                _armAi2 = 1;
                _armAi3 = 0f;
            }
            // Vanilla fires opposite its rest anchor: a mortar bomb arcing up/outward.
            _localAi0 += td;
            if (_localAi0 > 140f)
            {
                _localAi0 = 0f;
                FireCannonMortar();
            }
        }
        else
        {
            _armAi3 += td;
            if (_armAi3 >= 300f)
            {
                _localAi0 = 0f;
                _armAi2 = 0;
                _armAi3 = 0f;
            }
            Vector3 target = new(HeadCenter.X, ArmPlayerCenter.Y + 80f * Px, HeadCenter.Z);
            Approach(target, 6f, 0.08f, td);
            _localAi0 += td;
            if (_localAi0 > 40f)
            {
                _localAi0 = 0f;
                FireCannonAimed();
            }
        }
    }

    private void FireCannonMortar()
    {
        Vector3 anchor = RestAnchor();
        Vector3 dir = GlobalPosition - anchor;
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Up;
        Vector3 velPx = dir * 12f + new Vector3(
            (float)GD.RandRange(-0.4f, 0.4f), (float)GD.RandRange(-0.4f, 0.4f),
            (float)GD.RandRange(-0.4f, 0.4f));
        SpawnCannonBomb(velPx);
    }

    private void FireCannonAimed()
    {
        Vector3 dir = ArmPlayerCenter - GlobalPosition;
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
        Vector3 velPx = dir * 10f + new Vector3(
            (float)GD.RandRange(-0.4f, 0.4f), (float)GD.RandRange(-0.4f, 0.4f),
            (float)GD.RandRange(-0.4f, 0.4f));
        SpawnCannonBomb(velPx);
    }

    private void SpawnCannonBomb(Vector3 velPx)
    {
        var main = MainScene;
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return;
        Vector3 origin = GlobalPosition + velPx * 4f * Px;
        var bomb = main.SpawnManager.SpawnHostileProjectile(origin, velPx * Mps,
            new Color(1f, 0.45f, 0.15f), OwnerBoss!.MidScaledDamage(40f), 1.7f, 4.5f,
            OwnerBoss.Player ?? Player, "Projectile_102", 2, 0.03125f, 15f);
        if (bomb != null)
        {
            bomb.ArcGravity = 0.4f * Px * 3600f; // 0.4 px/tick^2 = 45 m/s^2
            ArmProjectilesFired++;
        }
    }

    // ===== Saw (NPC 129, aiStyle 33) =====
    private void TickSaw(float td, bool spinningHead)
    {
        Vector3 rest = RestAnchor();
        float distPx = (GlobalPosition - rest).Length() / Px;
        if (_armAi2 != 99 && distPx > 800f) _armAi2 = 99;
        else if (_armAi2 == 99 && distPx < 400f) _armAi2 = 0;

        if (_armAi2 == 99)
        {
            TickReturnToHead(td);
            return;
        }
        if (_armAi2 == 0 || _armAi2 == 3)
        {
            if (spinningHead)
            {
                ChasePlayer(7f, 0.12f, td);
                _armAi3 += td;
                if (_armAi3 >= 600f)
                {
                    _armAi2 = 0;
                    _armAi3 = 0f;
                }
            }
            else
            {
                Approach(OrbitTarget(), 8f, 0.3f, td);
                _armAi3 += td;
                if (_armAi3 >= 300f)
                {
                    _armAi2 += 1;
                    _armAi3 = 0f;
                }
            }
        }
        else if (_armAi2 == 1)
        {
            // Rise above the head, then charge straight through the player at 22 px/tick.
            _velPx.X *= Mathf.Pow(0.95f, td);
            _velPx.Z *= Mathf.Pow(0.95f, td);
            _velPx.Y += 0.1f * td;
            if (_velPx.Y > 8f) _velPx.Y = 8f;
            if (GlobalPosition.Y >= HeadCenter.Y + 225f * Px)
            {
                Vector3 dir = ArmPlayerCenter - GlobalPosition;
                dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Down;
                _velPx = dir * 22f;
                _armAi2 = 2;
                ArmDives++;
            }
        }
        else if (_armAi2 == 2)
        {
            if (GlobalPosition.Y <= ArmPlayerCenter.Y || _velPx.Y > 0f)
            {
                _armAi2 = 3;
                _armAi3 = 0f;
            }
        }
        else if (_armAi2 == 4)
        {
            ChasePlayer(7f, 0.12f, td);
            _armAi3 += td;
            if (_armAi3 >= 600f)
            {
                _armAi2 = 0;
                _armAi3 = 0f;
            }
        }
    }

    // ===== Vice (NPC 130, aiStyle 34) =====
    private void TickVice(float td, bool spinningHead)
    {
        Vector3 rest = RestAnchor();
        float distPx = (GlobalPosition - rest).Length() / Px;
        if (_armAi2 != 99 && distPx > 800f) _armAi2 = 99;
        else if (_armAi2 == 99 && distPx < 400f) _armAi2 = 0;

        if (_armAi2 == 99)
        {
            TickReturnToHead(td);
            return;
        }
        if (_armAi2 == 0 || _armAi2 == 3)
        {
            if (spinningHead)
            {
                Vector3 deltaPx = (ArmPlayerCenter - GlobalPosition) / Px;
                Vector3 desired = deltaPx.LengthSquared() > 0.0001f
                    ? deltaPx.Normalized() * 12f
                    : Vector3.Zero;
                if (_velPx.LengthSquared() < 4f) _velPx = desired;
                else _velPx *= Mathf.Pow(0.97f, td);
                _armAi3 += td;
                if (_armAi3 >= 600f)
                {
                    _armAi2 = 0;
                    _armAi3 = 0f;
                }
            }
            else
            {
                Approach(OrbitTarget(), 8f, 0.3f, td);
                _armAi3 += td;
                if (_armAi3 >= 600f)
                {
                    _armAi2 += 1;
                    _armAi3 = 0f;
                }
            }
        }
        else if (_armAi2 == 1)
        {
            Vector3 target = HeadCenter + new Vector3(280f * Px, 305f * Px, 0f);
            Approach(target, 9f, 0.5f, td);
            if (GlobalPosition.Y >= HeadCenter.Y + 305f * Px)
            {
                Vector3 dir = ArmPlayerCenter - GlobalPosition;
                dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Down;
                _velPx = dir * 20f;
                _armAi2 = 2;
                ArmDives++;
            }
        }
        else if (_armAi2 == 2)
        {
            if (GlobalPosition.Y <= ArmPlayerCenter.Y || _velPx.Y > 0f)
            {
                if (_armAi3 >= 4f)
                {
                    _armAi2 = 3;
                    _armAi3 = 0f;
                }
                else
                {
                    _armAi2 = 1;
                    _armAi3 += 1f;
                }
            }
        }
        else if (_armAi2 == 4)
        {
            Vector3 target = HeadCenter + new Vector3(650f * Px, -240f * Px, 0f);
            Approach(target, 12f, 0.5f, td);
            if (Mathf.Abs(GlobalPosition.X - HeadCenter.X) > 500f * Px)
            {
                Vector3 dir = ArmPlayerCenter - GlobalPosition;
                dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Down;
                _velPx = dir * 17f;
                _armAi2 = 5;
                ArmDives++;
            }
        }
        else if (_armAi2 == 5)
        {
            Vector3 toPlayer = ArmPlayerCenter - GlobalPosition;
            float passed = _velPx.LengthSquared() > 0.01f
                ? toPlayer.Dot(_velPx.Normalized())
                : 0f;
            if (passed < -100f * Px)
            {
                if (_armAi3 >= 4f)
                {
                    _armAi2 = 0;
                    _armAi3 = 0f;
                }
                else
                {
                    _armAi2 = 4;
                    _armAi3 += 1f;
                }
            }
        }
    }

    // ===== Laser (NPC 131, aiStyle 36) =====
    private void TickLaser(float td, bool spinningHead)
    {
        if (_armAi2 == 0 || _armAi2 == 3)
        {
            Approach(OrbitTarget(), 8f, 0.25f, td);
            _armAi3 += td;
            if (_armAi3 >= 800f)
            {
                _armAi2 += 1;
                _armAi3 = 0f;
            }
            if (spinningHead) _localAi0 += 3f * td;
            _localAi0 += td;
            if (_localAi0 > 200f)
            {
                _localAi0 = 0f;
                FireLaser(8f, 0.05f, 8);
            }
        }
        else if (_armAi2 == 1)
        {
            _armAi3 += td;
            if (_armAi3 >= 200f)
            {
                _localAi0 = 0f;
                _armAi2 = 0;
                _armAi3 = 0f;
            }
            Vector3 target = ArmPlayerCenter + new Vector3(-350f * Px, 20f * Px, 0f);
            Approach(target, 7f, 0.1f, td);
            _localAi0 += td;
            if (_localAi0 > 80f)
            {
                _localAi0 = 0f;
                FireLaser(10f, 0.05f, 8);
            }
        }
        else
        {
            _armAi2 = 0;
        }
    }

    private void FireLaser(float speedPx, float spread, float aheadTicks)
    {
        Vector3 dir = ArmPlayerCenter - GlobalPosition;
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
        Vector3 velPx = dir * speedPx;
        if (spread > 0f)
        {
            float noise = 40f * spread;
            velPx += new Vector3((float)GD.RandRange(-noise, noise), (float)GD.RandRange(-noise, noise),
                (float)GD.RandRange(-noise, noise)) * 0.5f;
        }
        var main = MainScene;
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return;
        Vector3 origin = GlobalPosition + velPx * aheadTicks * Px;
        main.SpawnManager.SpawnHostileProjectile(origin, velPx * Mps, new Color(0.95f, 0.35f, 0.75f),
            OwnerBoss!.MidScaledDamage(25f), 0.25f, 4.0f, OwnerBoss.Player ?? Player,
            "Projectile_100", 1, 0.03f, 8f);
        ArmProjectilesFired++;
    }
}
