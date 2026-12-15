using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Plantera's three invulnerable grappling hooks (vanilla NPC 263) and the phase-2
/// tentacles (vanilla NPC 264, which have independent health and can be destroyed).
/// </summary>
public partial class PlanteraAppendage : BossPart
{
    public bool IsHook { get; set; }
    public int SlotIndex { get; set; }
    public int SlotCount { get; set; } = 3;
    public bool HookAnchored { get; private set; }
    public Vector3 HookAnchor { get; private set; }

    private Vector3 _anchor;
    private float _retargetTimer;

    private bool TryFindTerrainAnchor(Player player, out Vector3 anchor)
    {
        anchor = GlobalPosition;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { player.GetRid() };
        for (int attempt = 0; attempt < 6; attempt++)
        {
            float angle = (SlotIndex + attempt * 1.37f) * Mathf.Tau / Mathf.Max(1, SlotCount) + (float)GD.RandRange(-0.35, 0.35);
            float radius = 6.5f + (float)GD.RandRange(0f, 3.0f);
            Vector3 around = player.GlobalPosition + new Vector3(Mathf.Cos(angle) * radius, 1.5f, Mathf.Sin(angle) * radius);
            var downQuery = PhysicsRayQueryParameters3D.Create(around + Vector3.Up * 8f, around + Vector3.Down * 12f, 1, exclude);
            var downHit = space.IntersectRay(downQuery);
            if (downHit.Count > 0 && downHit["collider"].AsGodotObject() is VoxelTerrain)
            {
                Vector3 pos = downHit["position"].AsVector3();
                Vector3 normal = downHit.ContainsKey("normal") ? downHit["normal"].AsVector3() : Vector3.Up;
                anchor = pos + normal * 0.35f;
                return true;
            }
            Vector3 from = player.GlobalPosition + new Vector3(Mathf.Cos(angle) * 10.5f, 1.2f, Mathf.Sin(angle) * 10.5f);
            Vector3 to = player.GlobalPosition + new Vector3(Mathf.Cos(angle) * 2.5f, 1.2f, Mathf.Sin(angle) * 2.5f);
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

    protected override void TickPart(float dt)
    {
        if (OwnerBoss == null) return;
        var player = OwnerBoss.Player ?? Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;

        if (IsHook)
        {
            // Vanilla Plantera hooks periodically shoot out and attach to solid tiles around
            // the arena; Plantera is pulled toward their average anchor position.
            _retargetTimer -= dt;
            bool tooFar = HookAnchored && _anchor.DistanceTo(player.GlobalPosition) > 12f;
            if (!HookAnchored || _retargetTimer <= 0f || tooFar)
            {
                if (TryFindTerrainAnchor(player, out Vector3 terrainAnchor))
                {
                    _anchor = terrainAnchor;
                    HookAnchored = true;
                }
                else
                {
                    _anchor = FallbackOrbitAnchor(player);
                    HookAnchored = false;
                }
                HookAnchor = _anchor;
                float baseInterval = (float)GD.RandRange(4.0f, 7.0f);
                _retargetTimer = OwnerBoss.CurrentPhaseIndex > 0 ? baseInterval * 0.7f : baseInterval;
            }
            Vector3 anchor = HookAnchored ? _anchor : FallbackOrbitAnchor(player);
            if (_partClock <= 0.021f) GlobalPosition = anchor;
            Vector3 toAnchor = anchor - GlobalPosition;
            Velocity = toAnchor.LengthSquared() > 0.01f
                ? toAnchor.Normalized() * Mathf.Min(MoveSpeed, toAnchor.Length() * 3f)
                : Vector3.Zero;
        }
        else
        {
            float angle = SlotIndex * Mathf.Tau / Mathf.Max(1, SlotCount) + _partClock * 0.65f;
            float reach = 3.1f + Mathf.Sin(_partClock * 2.1f + SlotIndex * 1.3f) * 0.7f;
            Vector3 anchor = OwnerBoss.GlobalPosition + new Vector3(
                Mathf.Cos(angle) * reach,
                Mathf.Sin(angle * 2.0f + SlotIndex) * 1.15f - 0.25f,
                Mathf.Sin(angle) * reach);
            if (_partClock <= 0.021f) GlobalPosition = anchor;
            Vector3 toAnchor = anchor - GlobalPosition;
            Velocity = toAnchor.LengthSquared() > 0.01f
                ? toAnchor.Normalized() * Mathf.Min(MoveSpeed, toAnchor.Length() * 4f)
                : Vector3.Zero;
        }
    }
}
