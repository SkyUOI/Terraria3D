using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Skeletron's two detached hands (NPC 36, aiStyle 12). Each hand hovers to one side
/// and slightly below Skeletron, periodically rises above the skull, then dives
/// straight at the player before returning to its guard offset. Expert/Master raises
/// the dive speed (18 / 21 / 24 px per tick in Classic / Expert / Red Hat) and life
/// follows vanilla NPC 36 scaling (x1.3 life tweak).
/// </summary>
public partial class SkeletronHand : BossPart
{
    public int Side { get; set; } = -1; // -1 = left hand, +1 = right hand
    public int HandState { get; private set; }
    public int DiveCount { get; private set; }
    public float ChargeTicks { get; private set; }

    private Vector3 _velocityPx;
    private Vector3 _diveVelocityPx;
    private float _stateTicks;

    public override void _Ready()
    {
        base._Ready();
        if (DisableContactDamage)
            GetNodeOrNull<Area3D>("ContactArea")?.QueueFree();
    }

    private Boss? HandOwner => OwnerBoss;
    private bool HandOwnerAlive => HandOwner != null && GodotObject.IsInstanceValid(HandOwner) && !HandOwner.IsDead;

    private Vector3 HoverTarget()
    {
        if (!HandOwnerAlive || HandOwner!.Player == null || !GodotObject.IsInstanceValid(HandOwner.Player))
            return GlobalPosition;
        Vector3 toPlayer = HandOwner.Player!.GlobalPosition - HandOwner.GlobalPosition;
        toPlayer.Y = 0f;
        if (toPlayer.LengthSquared() < 0.0001f) toPlayer = Vector3.Forward;
        toPlayer = toPlayer.Normalized();
        Vector3 right = toPlayer.Cross(Vector3.Up).Normalized();
        // Vanilla: boss center - 200px * side horizontally, boss top + 230px down.
        return HandOwner.GlobalPosition + right * (200f * 0.03125f * Side) - Vector3.Up * (230f * 0.03125f);
    }

    private bool BossIsSpinningOrRushing => HandOwner != null &&
        (HandOwner.TypeId == "DungeonGuardian" || HandOwner.SkeletronState is 1 or 2 or 3);

    protected override void TickPart(float dt)
    {
        if (!HandOwnerAlive || HandOwner!.Player == null || !GodotObject.IsInstanceValid(HandOwner.Player))
            return;

        float tickDelta = Mathf.Min(dt * 60f, 4f);
        _stateTicks += tickDelta;
        bool expert = HandOwner.PreHardExpertMode;

        switch (HandState)
        {
            case 2: // Dive state: straight line at the player until passing them or leaving bounds.
                {
                    Vector3 playerCenter = HandOwner.Player.GlobalPosition + Vector3.Up * 0.75f;
                    Vector3 toPlayer = playerCenter - GlobalPosition;
                    bool passedPlayer = GlobalPosition.Y < HandOwner.Player.GlobalPosition.Y - 0.4f;
                    bool movingAway = _diveVelocityPx.LengthSquared() > 0.01f &&
                        _diveVelocityPx.Dot(playerCenter - GlobalPosition) <= 0f;
                    if (passedPlayer || movingAway || GlobalPosition.DistanceTo(HandOwner.Player.GlobalPosition) > 62f)
                    {
                        HandState = 3;
                        _stateTicks = 0f;
                    }
                    break;
                }
            case 1: // Rise above the skull before diving.
                {
                    Vector3 riseTarget = HandOwner.GlobalPosition + Vector3.Up * (200f * 0.03125f) +
                        Vector3.Right * (200f * 0.03125f * Side);
                    Vector3 toRise = riseTarget - GlobalPosition;
                    float maxSpeed = 18f;
                    _velocityPx = SteerPx(_velocityPx, toRise, 0.1f, tickDelta, maxSpeed);
                    if (GlobalPosition.Y >= HandOwner.GlobalPosition.Y + 200f * 0.03125f - 0.25f)
                    {
                        Vector3 target = HandOwner.Player.GlobalPosition + Vector3.Up * 0.75f;
                        Vector3 dir = target - GlobalPosition;
                        if (dir.LengthSquared() < 0.001f) dir = Vector3.Down;
                        dir = dir.Normalized();
                        float diveSpeed = expert ? 21f : 18f;
                        _diveVelocityPx = dir * diveSpeed;
                        _velocityPx = _diveVelocityPx;
                        HandState = 2;
                        _stateTicks = 0f;
                        DiveCount++;
                    }
                    break;
                }
            case 3: // Return to guard post.
                {
                    Vector3 hover = HoverTarget();
                    _velocityPx = SteerPx(_velocityPx, hover - GlobalPosition, 0.08f, tickDelta, 8f);
                    if (GlobalPosition.DistanceTo(hover) < 0.9f || _stateTicks > 150f)
                    {
                        HandState = 0;
                        _stateTicks = 0f;
                    }
                    break;
                }
            default: // 0: Guard hover beside the skull, charging the next dive.
                {
                    Vector3 hover = HoverTarget();
                    _velocityPx = SteerPx(_velocityPx, hover - GlobalPosition, 0.08f, tickDelta, 8f);
                    if (!BossIsSpinningOrRushing)
                    {
                        ChargeTicks += tickDelta;
                        if (ChargeTicks >= 300f)
                        {
                            ChargeTicks = 0f;
                            HandState = 1;
                            _stateTicks = 0f;
                        }
                    }
                    else
                    {
                        ChargeTicks = 0f;
                    }
                    break;
                }
        }

        // Move kinematically in 3D like the vanilla no-gravity/no-tile-collide hand.
        Velocity = _velocityPx * (0.03125f * 60f);
    }

    private static Vector3 SteerPx(Vector3 current, Vector3 delta, float accelPerTick, float tickDelta, float maxSpeed)
    {
        Vector3 desired = delta;
        float len = desired.Length();
        if (len > 0.0001f) desired = desired / len * maxSpeed; else desired = Vector3.Zero;
        Vector3 diff = desired - current;
        float maxStep = accelPerTick * tickDelta;
        if (diff.LengthSquared() <= maxStep * maxStep)
            return desired;
        return current + diff.Normalized() * maxStep;
    }

    /// <summary>Force this hand into its upward-charge/dive cycle (tests/showcase).</summary>
    public void ForceDive()
    {
        HandState = 1;
        _stateTicks = 0f;
        ChargeTicks = 0f;
        _velocityPx = Vector3.Zero;
    }

    public override void OnDeath()
    {
        base.OnDeath();
    }
}
