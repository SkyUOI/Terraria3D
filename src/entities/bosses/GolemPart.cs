using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Independent Golem parts:
/// - Attached head NPC 246 (aiStyle 46): fires Fireball 258 and EyeBeam 259, switches to
///   aggressive free-fire at &lt;50% body life, and spawns the Free Head (249) on death.
/// - Free Head NPC 249 (aiStyle 48): hovers 300 px above the player and fires Fireball 258
///   and paired EyeBeam 259 volleys.
/// - Fists NPC 247 left / 248 right (aiStyle 47): attach to the body, wind up, launch at the
///   player, and fly back when more than 700 px from the body.
/// </summary>
public partial class GolemPart : BossPart
{
    public string GolemPartKind { get; set; } = "Head";

    private const float Px = Boss.MidPixelMeters;
    private const float Mps = Boss.MidMetersPerPxTick;

    // Head / FreeHead AI state (aiStyle 46 / 48).
    private float _headAi1;
    private float _headAi2;
    private int _headLocalSide;
    private Vector3 _freeVelPx;
    private float _freeAi1;
    private float _freeAi2;

    // Fist AI state (aiStyle 47).
    private int _fistState;
    private float _fistAi1;
    private float _fistTimer;
    private float _fistFlightTicks;
    private bool _fistHit;
    private Vector3 _fistVelPx;
    private Vector3 _fistPrevPos;

    public int FistState => _fistState;
    public int FistLaunches { get; private set; }
    public int FireballsFired { get; private set; }
    public int BeamVolleysFired { get; private set; }
    public float HeadAttackTimer => _headAi1;

    private bool IsFreeHead => GolemPartKind == "FreeHead";
    private bool IsFist => GolemPartKind is "FistLeft" or "FistRight";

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

    private Vector3 PlayerCenterSafe =>
        (OwnerBoss?.Player ?? Player) is { } p && GodotObject.IsInstanceValid(p)
            ? p.GlobalPosition + Vector3.Up * 0.75f
            : OwnerBoss?.GlobalPosition ?? GlobalPosition;

    protected override void TickPart(float dt)
    {
        if (OwnerBoss == null) return;
        var player = OwnerBoss.Player ?? Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        if (GetNodeOrNull<Node3D>("Model3D") is { } headModel)
        {
            Vector3 toPlayer = player.GlobalPosition + Vector3.Up * 0.75f - GlobalPosition;
            if (toPlayer.LengthSquared() > 0.0001f)
            {
                float yaw = Mathf.Atan2(toPlayer.X, toPlayer.Z);
                headModel.Rotation = new Vector3(0f,
                    Mathf.LerpAngle(headModel.Rotation.Y, yaw, Mathf.Min(1f, dt * 8f)), 0f);
            }
        }
        float td = Mathf.Min(dt * 60f, 4f);
        if (IsFist)
        {
            TickFist(dt, td, player);
            return;
        }
        if (IsFreeHead)
        {
            TickFreeHead(td);
            return;
        }
        TickAttachedHead(td, player);
    }

    // ===== Attached Head (NPC 246, aiStyle 46) =====
    private void TickAttachedHead(float td, Player player)
    {
        Vector3 anchor = OwnerBoss!.GlobalPosition + Vector3.Up * 1.45f;
        Vector3 delta = anchor - GlobalPosition;
        Velocity = delta * 16f;

        int ownerHp = OwnerBoss.Health?.CurrentHealth ?? 1;
        int ownerMax = OwnerBoss.Health?.MaxHealth ?? 1;
        float factor = OwnerBoss.GolemSpeedFactor;
        Vector3 pc = PlayerCenterSafe;

        if (ownerHp >= ownerMax * 0.5f)
        {
            // Vanilla ai[0] == 0: anchored firing of one Fireball every 300 ticks.
            _headAi1 += td;
            if (_headAi1 < 20f || _headAi1 > 280f)
                _headAi1 += 2f * (factor - 1f) / 3f * td;
            else
                _headAi1 += 1f * (factor - 1f) / 2f * td;
            if (_headAi1 >= 300f)
            {
                _headAi1 = 0f;
                Vector3 origin = GlobalPosition + Vector3.Down * 0.25f;
                FireGolemFireball(origin, pc, 8f, 18f);
            }
            return;
        }

        // Vanilla ai[0] == 1: aggressive free-fire at &lt;50% body life.
        float dxPx = (pc.X - GlobalPosition.X) / Px;
        if (dxPx < -80f) _headLocalSide = -1;
        else if (dxPx > 80f) _headLocalSide = 1;
        else _headLocalSide = 0;

        float num733 = (factor + 3f) / 4f;
        _headAi1 += num733 * td;
        if (ownerHp < ownerMax * 0.4f) _headAi1 += num733 * td;
        if (ownerHp < ownerMax * 0.2f) _headAi1 += num733 * td;
        if (_headAi1 >= 300f)
        {
            _headAi1 = 0f;
            Vector3 origin = GlobalPosition + Vector3.Down * (10f * Px) +
                Vector3.Right * (_headLocalSide * 40f * Px);
            FireGolemFireball(origin, pc, 8f, 24f);
        }

        _headAi2 += num733 * td;
        if (ownerHp < ownerMax / 3f) _headAi2 += num733 * td;
        if (ownerHp < ownerMax / 4f) _headAi2 += num733 * td;
        if (ownerHp < ownerMax / 5f) _headAi2 += num733 * td;
        if (!OwnerBoss.MidHasLineOfSightFrom(GlobalPosition, pc))
            _headAi2 += 4f * td;
        if (_headAi2 > 60f + GD.RandRange(0, 599))
        {
            _headAi2 = 0f;
            Vector3 baseOrigin = GlobalPosition + Vector3.Up * (22f * Px);
            if (_headLocalSide == 0)
            {
                FireGolemBeam(baseOrigin - Vector3.Right * (18f * Px), pc, 11f, 28f);
                FireGolemBeam(baseOrigin + Vector3.Right * (18f * Px), pc, 11f, 28f);
            }
            else
            {
                Vector3 origin = baseOrigin + Vector3.Right * (_headLocalSide * 30f * Px);
                FireGolemBeam(origin, pc, 12f, 28f);
            }
            BeamVolleysFired++;
        }
    }

    // ===== Free Head (NPC 249, aiStyle 48) =====
    private void TickFreeHead(float td)
    {
        Vector3 pc = PlayerCenterSafe;
        Vector3 target = pc + Vector3.Up * (300f * Px);
        Vector3 deltaPx = (target - GlobalPosition) / Px;
        Vector3 desired = deltaPx * 0.06f;
        if (desired.Length() > 7f) desired = desired.Normalized() * 7f;
        _freeVelPx = new Vector3(
            SteerAxis(_freeVelPx.X, desired.X, 0.05f, td),
            SteerAxis(_freeVelPx.Y, desired.Y, 0.05f, td),
            SteerAxis(_freeVelPx.Z, desired.Z, 0.05f, td));
        Velocity = _freeVelPx * Mps;

        int ownerHp = OwnerBoss!.Health?.CurrentHealth ?? 1;
        int ownerMax = OwnerBoss.Health?.MaxHealth ?? 1;
        float factor = OwnerBoss.GolemSpeedFactor;
        Vector3 ownerCenter = OwnerBoss.GlobalPosition;

        float num761 = (factor + 4f) / 5f;
        _freeAi1 += num761 * td;
        if (ownerHp < ownerMax * 0.8f) _freeAi1 += num761 * td;
        if (ownerHp < ownerMax * 0.6f) _freeAi1 += num761 * td;
        if (ownerHp < ownerMax * 0.2f) _freeAi1 += num761 * td;
        if (ownerHp < ownerMax * 0.1f) _freeAi1 += num761 * td;
        if (!OwnerBoss.MidHasLineOfSightFrom(ownerCenter, pc))
            _freeAi1 = Mathf.Max(_freeAi1, 20f);
        if (_freeAi1 >= 300f)
        {
            _freeAi1 = 0f;
            Vector3 origin = GlobalPosition + Vector3.Up * (10f * Px);
            FireGolemFireball(origin, pc, 8f, 20f);
        }

        _freeAi2 += factor * td;
        if (ownerHp < ownerMax / 1.25f) _freeAi2 += factor * td;
        if (ownerHp < ownerMax / 1.5f) _freeAi2 += factor * td;
        if (ownerHp < ownerMax / 2f) _freeAi2 += factor * td;
        if (ownerHp < ownerMax / 3f) _freeAi2 += factor * td;
        if (ownerHp < ownerMax / 4f) _freeAi2 += factor * td;
        if (ownerHp < ownerMax / 5f) _freeAi2 += factor * td;
        if (ownerHp < ownerMax / 6f) _freeAi2 += factor * td;
        bool noLos = !OwnerBoss.MidHasLineOfSightFrom(ownerCenter, pc);
        if (noLos) _freeAi2 += factor * 10f * td;

        if (_freeAi2 > 100f + GD.RandRange(0, 4799))
        {
            _freeAi2 = 0f;
            float beamDamage = 24f;
            float beamSpeed = 11f;
            if (ownerHp < ownerMax * 0.5f) { beamDamage += 1f; beamSpeed += 0.25f; }
            if (ownerHp < ownerMax * 0.4f) { beamDamage += 1f; beamSpeed += 0.25f; }
            if (ownerHp < ownerMax * 0.3f) { beamDamage += 1f; beamSpeed += 0.25f; }
            if (ownerHp < ownerMax * 0.2f) { beamDamage += 1f; beamSpeed += 0.25f; }
            if (ownerHp < ownerMax * 0.1f) { beamDamage += 1f; beamSpeed += 0.25f; }
            Vector3 aim = pc;
            if (noLos)
            {
                beamDamage = (int)(beamDamage * 1.5f);
                beamSpeed *= 2.5f;
                if (OwnerBoss.Player != null && GodotObject.IsInstanceValid(OwnerBoss.Player))
                    aim += OwnerBoss.Player.Velocity * (GD.Randf() * 0.83f);
            }
            Vector3 baseOrigin = GlobalPosition + Vector3.Up * (50f * Px);
            FireGolemBeam(baseOrigin - Vector3.Right * (14f * Px), aim, beamSpeed, beamDamage);
            FireGolemBeam(baseOrigin + Vector3.Right * (14f * Px), aim, beamSpeed, beamDamage);
            BeamVolleysFired++;
        }
    }

    private void FireGolemFireball(Vector3 origin, Vector3 target, float speedPx, float baseDamage)
    {
        Vector3 dir = target - origin;
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
        OwnerBoss?.SpawnMidHazard(origin, dir * speedPx * Mps, new Color(1f, 0.45f, 0.12f),
            OwnerBoss.MidScaledDamage(baseDamage), 0.32f, 5.0f, "Projectile_258", 1, 0.04f, 8f);
        FireballsFired++;
    }

    private void FireGolemBeam(Vector3 origin, Vector3 target, float speedPx, float baseDamage)
    {
        Vector3 dir = target - origin;
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
        // Projectile 259 has extraUpdates = 1, so the vanilla speed is effectively doubled.
        float effectiveSpeedPx = speedPx * 2f;
        OwnerBoss?.SpawnMidHazard(origin + dir * 0.25f, dir * effectiveSpeedPx * Mps,
            new Color(1f, 0.32f, 0.18f), OwnerBoss.MidScaledDamage(baseDamage),
            0.25f, 5.0f, "Projectile_259", 1, 0.03f, 8f);
    }

    // ===== Fist (NPC 247 / 248, aiStyle 47) =====
    private Vector3 FistAnchor()
    {
        bool left = GolemPartKind == "FistLeft";
        Vector3 ownerVelocity = OwnerBoss?.Velocity ?? Vector3.Zero;
        return OwnerBoss!.GlobalPosition + ownerVelocity * (1f / 60f) +
            new Vector3(left ? -2.3f : 2.3f, 0.05f, 0f);
    }

    private void TickFist(float dt, float td, Player player)
    {
        bool left = GolemPartKind == "FistLeft";
        Vector3 anchor = FistAnchor();
        Vector3 pc = PlayerCenterSafe;
        float factor = OwnerBoss!.GolemSpeedFactor;
        int fistHp = Health?.CurrentHealth ?? 1;
        int fistMax = Health?.MaxHealth ?? 1;
        int ownerHp = OwnerBoss.Health?.CurrentHealth ?? 1;
        int ownerMax = OwnerBoss.Health?.MaxHealth ?? 1;

        if (_fistState == 0)
        {
            float speedPx = 14f;
            if (fistHp < fistMax / 2) speedPx += 3f;
            if (fistHp < fistMax / 4) speedPx += 3f;
            if (ownerHp < ownerMax) speedPx += 8f;
            speedPx *= (factor + 3f) / 4f;
            if (speedPx > 32f) speedPx = 32f;

            Vector3 delta = anchor - GlobalPosition;
            float dist = delta.Length();
            float threshold = (12f + speedPx) * Px;
            if (dist < threshold)
            {
                Velocity = dist > 0.0001f ? delta / Mathf.Max(dt, 0.0001f) : Vector3.Zero;
                _fistAi1 += factor * td;
                if (fistHp < fistMax / 2) _fistAi1 += factor * td;
                if (fistHp < fistMax / 4) _fistAi1 += factor * td;
                if (ownerHp < ownerMax) _fistAi1 += 10f * factor * td;
                if (_fistAi1 >= 60f)
                {
                    _fistAi1 = 0f;
                    bool shouldLaunch = left
                        ? GlobalPosition.X + 100f * Px > pc.X
                        : GlobalPosition.X - 100f * Px < pc.X;
                    if (shouldLaunch)
                    {
                        _fistState = 1;
                        _fistTimer = 0f;
                        _fistHit = false;
                    }
                }
            }
            else
            {
                Velocity = delta / dist * (speedPx * Mps);
            }
            return;
        }

        if (_fistState == 1)
        {
            GlobalPosition = anchor;
            Velocity = Vector3.Zero;
            _fistVelPx = Vector3.Zero;
            _fistTimer += td;
            if (_fistTimer >= 30f)
            {
                _fistState = 2;
                _fistTimer = 0f;
                _fistFlightTicks = 0f;
                _fistHit = false;
                _fistPrevPos = GlobalPosition;
                float speedPx = 12f;
                if (fistHp < fistMax / 2) speedPx += 4f;
                if (fistHp < fistMax / 4) speedPx += 4f;
                if (ownerHp < ownerMax) speedPx += 10f;
                speedPx *= (factor + 3f) / 4f;
                if (speedPx > 48f) speedPx = 48f;
                Vector3 dir = pc - GlobalPosition;
                dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
                _fistVelPx = dir * speedPx;
                FistLaunches++;
            }
            return;
        }

        // State 2: high-speed launch toward the player, return after 700 px or timeout.
        Velocity = _fistVelPx * Mps;
        if (!_fistHit && !player.IsDead)
        {
            Vector3 center = player.GlobalPosition + Vector3.Up * 0.75f;
            if (DistancePointSegment(center, _fistPrevPos, GlobalPosition) <= 1.35f)
            {
                _fistHit = true;
                Vector3 dir = _fistVelPx.LengthSquared() > 0.0001f
                    ? _fistVelPx.Normalized()
                    : (center - GlobalPosition).Normalized();
                player.TakeDamage(ContactDamage, dir, 3.5f, DamageType.Contact,
                    VanillaDeathMessages.ForEntity(this));
            }
        }
        _fistPrevPos = GlobalPosition;
        _fistFlightTicks += td;
        float fromAnchorPx = (GlobalPosition - anchor).Length() / Px;
        if (fromAnchorPx > 700f || _fistFlightTicks > 180f)
        {
            _fistState = 0;
            _fistTimer = 0f;
            _fistAi1 = 0f;
            _fistHit = false;
            _fistVelPx = Vector3.Zero;
        }
    }

    private static float DistancePointSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 0.000001f) return point.DistanceTo(a);
        float t = Mathf.Clamp((point - a).Dot(ab) / lenSq, 0f, 1f);
        return point.DistanceTo(a + ab * t);
    }

    protected override void OnPartDied()
    {
        if (GolemPartKind == "Head")
            OwnerBoss?.NotifyGolemHeadDestroyed(GlobalPosition);
        base.OnPartDied();
    }
}
