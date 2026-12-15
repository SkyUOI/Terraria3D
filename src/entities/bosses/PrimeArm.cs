using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Independent Skeletron Prime arm (vanilla NPC 128 Cannon, 129 Saw, 130 Vice, 131 Laser).
/// Each arm has its own vanilla health/defense/contact damage and attack pattern.
/// </summary>
public partial class PrimeArm : BossPart
{
    public string ArmKind { get; set; } = "Cannon";
    public int ArmIndex { get; set; }
    public int Side { get; set; } = -1;

    private float _attackTimer;
    private float _dashTimer;
    private Vector3 _dashVelocity;
    private float _dashCooldown;

    protected override void TickPart(float dt)
    {
        if (OwnerBoss == null) return;
        var player = OwnerBoss.Player ?? Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;

        Vector3 anchor = OwnerBoss.GlobalPosition + ArmOffset();
        if (_partClock <= 0.021f)
        {
            GlobalPosition = anchor;
            Velocity = Vector3.Zero;
            return;
        }
        _attackTimer += dt;
        _dashCooldown -= dt;

        if (_dashTimer > 0f)
        {
            _dashTimer -= dt;
            Velocity = _dashVelocity;
            return;
        }

        Vector3 toAnchor = anchor - GlobalPosition;
        Velocity = toAnchor.LengthSquared() > 0.01f
            ? toAnchor.Normalized() * Mathf.Min(MoveSpeed * 1.4f, toAnchor.Length() * 3f)
            : Vector3.Zero;

        if (player.IsDead) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.2f;
        Vector3 dir = player.GlobalPosition + Vector3.Up * 0.7f - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();

        if (ArmKind == "Cannon")
        {
            if (_attackTimer >= 2.3f)
            {
                _attackTimer = 0f;
                Vector3 aim = dir.Rotated(Vector3.Up, (float)GD.RandRange(-0.12, 0.12));
                SpawnPartHazard(origin, aim * 9.5f, new Color(1f, 0.45f, 0.15f), 30, 0.4f, 4.5f);
            }
        }
        else if (ArmKind == "Laser")
        {
            if (_attackTimer >= 1.55f)
            {
                _attackTimer = 0f;
                SpawnPartHazard(origin, dir * 13.5f, new Color(1f, 0.3f, 0.55f), 29, 0.26f, 4f);
            }
        }
        else
        {
            // Saw and Vice periodically dive at the player, then return to their anchor.
            if (_dashCooldown <= 0f && _attackTimer >= 3.8f)
            {
                _attackTimer = 0f;
                _dashCooldown = 2.4f;
                _dashTimer = 0.85f;
                float speed = ArmKind == "Saw" ? 15.5f : 14.0f;
                _dashVelocity = dir * speed;
            }
        }
    }

    private Vector3 ArmOffset() => ArmKind switch
    {
        "Cannon" => new Vector3(2.55f, 0.55f, 0f),
        "Saw" => new Vector3(-2.55f, 0.55f, 0f),
        "Vice" => new Vector3(1.9f, -1.25f, 0f),
        _ => new Vector3(-1.9f, -1.25f, 0f),
    };
}
