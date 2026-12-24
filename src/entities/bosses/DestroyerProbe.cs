using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// The Destroyer's Probe (vanilla NPC 139): spawned with a 1/25 chance when a body
/// segment is hit, flies around the player and fires a laser bolt every 120 ticks.
/// Mechdusa's two SpawnMechQueen Probes are linked to the Destroyer head at
/// +/-26 px rotated by its rotation, invulnerable, and lead their 8 px/tick shots.
/// </summary>
public partial class DestroyerProbe : BossPart
{
    private float _shootTimer;
    private Boss? _linkedDestroyer;

    public int FormationSide { get; private set; }
    public bool DetachedFromOwner { get; private set; }
    public int ProjectilesFired { get; private set; }
    public float LastLaserSpeedPx { get; private set; }

    public bool LinkedFormationActive
    {
        get
        {
            if (_linkedDestroyer == null || !GodotObject.IsInstanceValid(_linkedDestroyer) ||
                _linkedDestroyer.IsDead || _linkedDestroyer.IsQueuedForDeletion())
                return false;
            return _linkedDestroyer.MechdusaFormationActive;
        }
    }

    public void LinkMechdusaFormation(Boss destroyer, int side)
    {
        _linkedDestroyer = destroyer;
        FormationSide = side;
        _shootTimer = 0f;
        DamageImmune = true;
    }

    /// <summary>
    /// Vanilla Mechdusa Probes stop being linked/invulnerable when the Destroyer head
    /// dies (or the queen formation ends); normal Probes also outlive the Destroyer.
    /// </summary>
    public bool DetachFromOwner()
    {
        if (DetachedFromOwner) return true;
        if (OwnerBoss != null && GodotObject.IsInstanceValid(OwnerBoss) &&
            OwnerBoss.TypeId != "TheDestroyer")
            return false;
        OwnerBoss = null;
        DetachedFromOwner = true;
        _linkedDestroyer = null;
        FormationSide = 0;
        DamageImmune = false;
        _shootTimer = 0f;
        return true;
    }

    protected override void TickPart(float dt)
    {
        var owner = OwnerBoss;
        var player = (owner != null && GodotObject.IsInstanceValid(owner) ? owner.Player : null) ?? Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;

        if (LinkedFormationActive)
        {
            _shootTimer += dt;
            // Vanilla linked Probe: center = Destroyer.Center + RotatedBy(26*ai[3], 0,
            // Destroyer.rotation); invulnerable while the mechQueen link is up.
            float rotation = _linkedDestroyer!.MechdusaDestroyerRotation;
            Vector2 offset = new Vector2(26f * FormationSide, 0f).Rotated(rotation);
            GlobalPosition = _linkedDestroyer.GlobalPosition +
                new Vector3(offset.X, -offset.Y, 0f) * Boss.MidPixelMeters;
            Velocity = Vector3.Zero;
            DamageImmune = true;
            if (_shootTimer >= 2.0f)
            {
                _shootTimer = 0f;
                FireLaser(player, 8f, leadTarget: true);
            }
            return;
        }

        if (_linkedDestroyer != null)
        {
            // Queen formation ended (e.g. Prime died) or Destroyer is gone: release link.
            _linkedDestroyer = null;
            FormationSide = 0;
            _shootTimer = 0f;
        }
        DamageImmune = false;
        _shootTimer += dt;

        Vector3 orbit = player.GlobalPosition + new Vector3(
            Mathf.Cos(_partClock * 1.4f + _partClock * 0.01f) * 5.5f,
            3.2f + Mathf.Sin(_partClock * 2.0f) * 1.0f,
            Mathf.Sin(_partClock * 1.4f) * 5.5f);
        if (_partClock <= 0.021f) GlobalPosition = orbit;
        Vector3 toOrbit = orbit - GlobalPosition;
        Velocity = toOrbit.LengthSquared() > 0.01f
            ? toOrbit.Normalized() * Mathf.Min(MoveSpeed, toOrbit.Length() * 2.2f)
            : Vector3.Zero;

        if (_shootTimer >= 2.0f)
        {
            _shootTimer = 0f;
            FireLaser(player, 6f, leadTarget: false);
        }
    }

    private void FireLaser(Terraria3D.Player player, float speedPx, bool leadTarget)
    {
        Vector3 origin = GlobalPosition + Vector3.Up * 0.25f;
        Vector3 target = player.GlobalPosition + Vector3.Up * 0.75f;
        if (leadTarget)
        {
            // Vanilla Mechdusa Probe: target.Center - Center - target.Velocity * 20f,
            // normalized * 8 px/tick (vs normal 6 px/tick at the live center).
            target -= player.Velocity * (20f / 60f);
        }
        Vector3 dir = target - origin;
        if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
        dir = dir.Normalized();
        // Vanilla NPC 139: projectile 84 (PinkLaser), GetAttackDamage_ForProjectiles(25,22).
        int laserDamage = ScaleDamage(25, 0.88f);
        var hazard = MainScene?.SpawnManager?.SpawnHostileProjectile(
            origin, dir * (speedPx * Boss.MidMetersPerPxTick), new Color(1f, 0.42f, 0.86f),
            laserDamage, 0.25f, 3.0f, player, "Projectile_84", 1, 0.03f, 8f);
        if (hazard != null)
        {
            ProjectilesFired++;
            LastLaserSpeedPx = speedPx;
        }
    }
}
