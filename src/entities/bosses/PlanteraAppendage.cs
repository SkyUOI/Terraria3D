using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Plantera's three invulnerable grappling hooks (vanilla NPC 263, aiStyle 52) and the
/// phase-2 tentacles (vanilla NPC 264, aiStyle 53, independent health and destroyable).
/// </summary>
public partial class PlanteraAppendage : BossPart
{
    public bool IsHook { get; set; }
    public int SlotIndex { get; set; }
    public int SlotCount { get; set; } = 3;
    public bool HookAnchored { get; private set; }
    public Vector3 HookAnchor { get; private set; }
    /// <summary>Expert mode: index of the Plantera hook this tentacle is attached to (-1 = free).</summary>
    public int AttachedHookSlot { get; set; } = -1;

    private float _retargetTicks;
    private bool _hookWasFar;
    private Vector3 _fallbackAnchor;
    private Vector3 _tentacleTargetDir = Vector3.Forward;
    private float _tentacleTimer;
    private float _tentacleTimerInit = -1f;
    private Vector3 _tentacleVelPx;

    private bool TryFindTerrainAnchor(Player player, out Vector3 anchor)
    {
        anchor = GlobalPosition;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { player.GetRid() };
        for (int attempt = 0; attempt < 8; attempt++)
        {
            float angle = (SlotIndex + attempt * 1.37f) * Mathf.Tau / Mathf.Max(1, SlotCount) +
                (float)GD.RandRange(-0.45, 0.45);
            float radius = 7.0f + (float)GD.RandRange(0f, 4.0f);
            Vector3 around = player.GlobalPosition + new Vector3(Mathf.Cos(angle) * radius, 1.5f, Mathf.Sin(angle) * radius);
            var downQuery = PhysicsRayQueryParameters3D.Create(around + Vector3.Up * 10f, around + Vector3.Down * 14f, 1, exclude);
            var downHit = space.IntersectRay(downQuery);
            if (downHit.Count > 0 && downHit["collider"].AsGodotObject() is VoxelTerrain)
            {
                Vector3 pos = downHit["position"].AsVector3();
                Vector3 normal = downHit.ContainsKey("normal") ? downHit["normal"].AsVector3() : Vector3.Up;
                anchor = pos + normal * 0.35f;
                return true;
            }
            Vector3 from = player.GlobalPosition + new Vector3(Mathf.Cos(angle) * 12f, 1.2f, Mathf.Sin(angle) * 12f);
            Vector3 to = player.GlobalPosition + new Vector3(Mathf.Cos(angle) * 3f, 1.2f, Mathf.Sin(angle) * 3f);
            var sideQuery = PhysicsRayQueryParameters3D.Create(from, to, 1, exclude);
            var sideHit = space.IntersectRay(sideQuery);
            if (sideHit.Count > 0 && sideHit["collider"].AsGodotObject() is VoxelTerrain)
            {
                Vector3 pos = sideHit["position"].AsVector3();
                Vector3 normal = sideHit.ContainsKey("normal") ? sideHit["normal"].AsVector3() : (to - from).Normalized();
                anchor = pos + normal * 0.35f;
                return true;
            }
        }
        return false;
    }

    private Vector3 FallbackOrbitAnchor(Player player)
    {
        float angle = SlotIndex * Mathf.Tau / Mathf.Max(1, SlotCount) + _partClock * 0.22f;
        return player.GlobalPosition + new Vector3(
            Mathf.Cos(angle) * 6.4f,
            2.5f + Mathf.Sin(_partClock * 0.9f + SlotIndex) * 1.1f,
            Mathf.Sin(angle) * 6.4f);
    }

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

    protected override void TickPart(float dt)
    {
        if (OwnerBoss == null) return;
        var player = OwnerBoss.Player ?? Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        float td = Mathf.Min(dt * 60f, 4f);

        if (IsHook)
        {
            TickHook(dt, td, player);
            return;
        }
        TickTentacle(dt, td);
    }

    private void TickHook(float dt, float td, Player player)
    {
        // Vanilla aiStyle 52: retarget countdown ticks down faster below 50% / 25% life and
        // while Plantera is enraged. Hooks fly to the new terrain anchor at 6/8/10 px/tick.
        if (_retargetTicks <= 0f)
            SelectHookAnchor(player);
        float hp = OwnerBoss!.Health?.CurrentHealth ?? 1;
        float max = OwnerBoss.Health?.MaxHealth ?? 1;
        int hpStep = 1;
        if (hp < max / 2f) hpStep += 2;
        if (hp < max / 4f) hpStep += 2;
        if (OwnerBoss.PlanteraEnraged) hpStep += 6;
        _retargetTicks -= hpStep * td;
        if (_retargetTicks <= 0f)
            SelectHookAnchor(player);

        float speedPx = 6f;
        if (hp < max / 2f) speedPx = 8f;
        if (hp < max / 4f) speedPx = 10f;
        if (OwnerBoss.MidExpertMode) speedPx += 1f;
        if (OwnerBoss.MidExpertMode && hp < max / 2f) speedPx += 1f;
        if (OwnerBoss.PlanteraEnraged) speedPx *= 2f;

        Vector3 anchor = HookAnchored ? HookAnchor : _fallbackAnchor;
        if (!HookAnchored)
        {
            _fallbackAnchor = FallbackOrbitAnchor(player);
            anchor = _fallbackAnchor;
        }
        Vector3 delta = anchor - GlobalPosition;
        float dist = delta.Length();
        float speedMps = speedPx * Boss.MidMetersPerPxTick;
        float snapMeters = (12f + speedPx) * Boss.MidPixelMeters;
        bool closeToAnchor = dist <= snapMeters;
        // Vanilla aiStyle 52: getGoodWorld + localAI[3] (was far) spawns thorns on arrival.
        if (WorldPlan.GetGoodWorld)
        {
            if (closeToAnchor && _hookWasFar)
            {
                _hookWasFar = false;
                OwnerBoss?.SpawnPlanteraThornsFromHook(GlobalPosition);
            }
            else if (!closeToAnchor)
            {
                _hookWasFar = true;
            }
        }
        if (closeToAnchor && dist > 0.0001f)
            Velocity = delta / Mathf.Max(dt, 0.0001f) * 0.5f;
        else if (dist > 0.0001f)
            Velocity = delta / dist * speedMps;
        else
            Velocity = Vector3.Zero;
        // HookAnchor stays the terrain target point while the sprite travels toward it.
    }

    private void SelectHookAnchor(Player player)
    {
        if (TryFindTerrainAnchor(player, out Vector3 terrainAnchor))
        {
            HookAnchor = terrainAnchor;
            HookAnchored = true;
        }
        else
        {
            _fallbackAnchor = FallbackOrbitAnchor(player);
            HookAnchor = _fallbackAnchor;
            HookAnchored = false;
        }
        _retargetTicks = (float)GD.RandRange(300f, 600f);
    }

    private void TickTentacle(float dt, float td)
    {
        if (OwnerBoss == null) return;
        if (_tentacleTimerInit < 26f)
        {
            _tentacleTimerInit = 26f;
            float angle = SlotIndex * Mathf.Tau / 8f;
            if (AttachedHookSlot >= 0)
                angle += AttachedHookSlot * 0.7f;
            _tentacleTargetDir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle * 1.7f) * 0.45f, Mathf.Sin(angle));
            if (_tentacleTargetDir.LengthSquared() < 0.01f) _tentacleTargetDir = Vector3.Forward;
            _tentacleTargetDir = _tentacleTargetDir.Normalized();
            _tentacleTimer = (float)GD.RandRange(0f, 90f);
        }
        _tentacleTimer -= td;
        if (_tentacleTimer <= 0f)
        {
            _tentacleTimer = (float)GD.RandRange(120f, 480f);
            float yaw = (float)GD.RandRange(0f, Mathf.Tau);
            float pitch = (float)GD.RandRange(-0.55f, 0.55f);
            _tentacleTargetDir = new Vector3(
                Mathf.Cos(pitch) * Mathf.Cos(yaw), Mathf.Sin(pitch), Mathf.Cos(pitch) * Mathf.Sin(yaw)).Normalized();
        }

        Vector3 parent = OwnerBoss.GlobalPosition;
        if (AttachedHookSlot >= 0 && OwnerBoss.TryGetPlanteraHookCenterForSlot(AttachedHookSlot, out Vector3 hookCenter))
            parent = hookCenter;

        float hp = OwnerBoss.Health?.CurrentHealth ?? 1;
        float max = OwnerBoss.Health?.MaxHealth ?? 1;
        float hpFrac = max > 0f ? Mathf.Clamp(hp / max, 0f, 1f) : 1f;
        float radiusPx = 200f;
        if (hpFrac < 0.25f) radiusPx += 100f;
        if (hpFrac < 0.10f) radiusPx += 100f;
        float accel = 0.2f;
        if (OwnerBoss.MidExpertMode)
        {
            radiusPx += (1f - hpFrac) * 300f;
            accel += 0.3f;
        }
        Vector3 target = parent + _tentacleTargetDir * (radiusPx * Boss.MidPixelMeters);
        Vector3 delta = target - GlobalPosition;
        Vector3 deltaPx = delta / Boss.MidPixelMeters;
        Vector3 desired = deltaPx * 0.08f;
        if (desired.Length() > 8f) desired = desired.Normalized() * 8f;
        _tentacleVelPx = new Vector3(
            SteerAxis(_tentacleVelPx.X, desired.X, accel, td),
            SteerAxis(_tentacleVelPx.Y, desired.Y, accel, td),
            SteerAxis(_tentacleVelPx.Z, desired.Z, accel, td));
        if (_tentacleVelPx.Length() > 8f) _tentacleVelPx = _tentacleVelPx.Normalized() * 8f;
        Velocity = _tentacleVelPx * Boss.MidMetersPerPxTick;
    }
}
