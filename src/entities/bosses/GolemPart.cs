using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Independent Golem parts: the attached head (246), the invulnerable free head spawned
/// after it is destroyed (249), and the two launchable fists (247 left / 248 right).
/// </summary>
public partial class GolemPart : BossPart
{
    public string GolemPartKind { get; set; } = "Head";

    private float _shootTimer;
    private int _fistState;
    private float _fistTimer;
    private bool _fistHit;
    private Vector3 _fistVelocity;

    private bool IsFreeHead => GolemPartKind == "FreeHead";
    private bool IsFist => GolemPartKind is "FistLeft" or "FistRight";

    protected override void TickPart(float dt)
    {
        if (OwnerBoss == null) return;
        var player = OwnerBoss.Player ?? Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;

        if (IsFist)
        {
            TickFist(dt, player);
            return;
        }

        Vector3 towardPlayer = player.GlobalPosition - OwnerBoss.GlobalPosition;
        towardPlayer.Y = 0f;
        towardPlayer = towardPlayer.LengthSquared() > 0.01f ? towardPlayer.Normalized() * 0.32f : Vector3.Zero;
        Vector3 anchor = OwnerBoss.GlobalPosition + towardPlayer + new Vector3(
            IsFreeHead ? Mathf.Sin(_partClock * 0.9f) * 1.3f : 0f,
            IsFreeHead ? 2.9f + Mathf.Sin(_partClock * 2.0f) * 0.25f : 1.45f + Mathf.Sin(_partClock * 1.8f) * 0.18f,
            0f);
        if (_partClock <= 0.021f) GlobalPosition = anchor;
        Vector3 toAnchor = anchor - GlobalPosition;
        Velocity = toAnchor.LengthSquared() > 0.01f
            ? toAnchor.Normalized() * Mathf.Min(12f, toAnchor.Length() * 5f)
            : Vector3.Zero;

        if (player.IsDead) return;
        _shootTimer += dt;
        float interval = IsFreeHead ? 2.1f : (OwnerBoss.CurrentPhaseIndex > 0 ? 2.1f : 3.0f);
        if (_shootTimer >= interval)
        {
            _shootTimer = 0f;
            Vector3 origin = GlobalPosition + Vector3.Up * 0.2f;
            Vector3 dir = player.GlobalPosition + Vector3.Up * 0.7f - origin;
            if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
            dir = dir.Normalized();
            if (OwnerBoss.CurrentPhaseIndex > 0 || IsFreeHead)
            {
                Vector3 left = dir.Rotated(Vector3.Up, -0.16f);
                Vector3 right = dir.Rotated(Vector3.Up, 0.16f);
                SpawnPartHazard(origin, left * 9.5f, new Color(1f, 0.45f, 0.12f), 24, 0.4f, 4.5f);
                SpawnPartHazard(origin, right * 9.5f, new Color(1f, 0.45f, 0.12f), 24, 0.4f, 4.5f);
            }
            else
            {
                SpawnPartHazard(origin, dir * 9.5f, new Color(1f, 0.45f, 0.12f), 24, 0.42f, 4.5f);
            }
        }
    }

    private void TickFist(float dt, Player player)
    {
        bool left = GolemPartKind == "FistLeft";
        Vector3 anchor = OwnerBoss!.GlobalPosition + new Vector3(left ? -2.3f : 2.3f, 0.05f, 0f);
        if (_partClock <= 0.021f && _fistState == 0)
        {
            GlobalPosition = anchor;
            Velocity = Vector3.Zero;
            return;
        }

        if (_fistState == 0)
        {
            Vector3 toAnchor = anchor - GlobalPosition;
            Velocity = toAnchor.LengthSquared() > 0.01f
                ? toAnchor.Normalized() * Mathf.Min(7.5f, toAnchor.Length() * 4f)
                : Vector3.Zero;
            _fistTimer += dt;
            float chargeInterval = OwnerBoss.CurrentPhaseIndex > 0 ? 3.1f : 4.4f;
            if (_fistTimer >= chargeInterval)
            {
                _fistTimer = 0f;
                _fistState = 1;
                _fistHit = false;
            }
        }
        else if (_fistState == 1)
        {
            Velocity = Vector3.Zero;
            _fistTimer += dt;
            if (_fistTimer >= 0.32f)
            {
                _fistState = 2;
                _fistTimer = 0f;
                Vector3 origin = GlobalPosition;
                Vector3 dir = player.GlobalPosition + Vector3.Up * 0.7f - origin;
                if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
                _fistVelocity = dir.Normalized() * 14.5f;
            }
        }
        else
        {
            _fistTimer += dt;
            Velocity = _fistVelocity;
            if (!_fistHit && !player.IsDead)
            {
                Vector3 center = player.GlobalPosition + Vector3.Up * 0.7f;
                if (center.DistanceTo(GlobalPosition) <= 1.55f)
                {
                    _fistHit = true;
                    Vector3 dir = _fistVelocity.LengthSquared() > 0.01f ? _fistVelocity.Normalized() : Vector3.Forward;
                    player.TakeDamage(ContactDamage, dir, 3.5f, DamageType.Contact);
                }
            }
            if (_fistTimer >= 0.85f)
            {
                _fistState = 0;
                _fistTimer = 0f;
            }
        }
    }

    protected override void OnPartDied()
    {
        if (GolemPartKind == "Head")
            OwnerBoss?.NotifyGolemHeadDestroyed(GlobalPosition);
        base.OnPartDied();
    }
}
