using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// The Destroyer's Probe (vanilla NPC 139): spawned with a 1/25 chance when a body
/// segment is hit, flies around the player and fires a laser bolt every 120 ticks.
/// </summary>
public partial class DestroyerProbe : BossPart
{
    private float _shootTimer;

    protected override void TickPart(float dt)
    {
        var player = OwnerBoss?.Player ?? Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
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
            Vector3 origin = GlobalPosition + Vector3.Up * 0.25f;
            Vector3 dir = (player.GlobalPosition + Vector3.Up * 0.7f - origin);
            if (dir.LengthSquared() < 0.001f) dir = Vector3.Forward;
            dir = dir.Normalized();
            string difficulty = MainScene?.WorldDifficulty ?? "Classic";
            int laserDamage = difficulty is "Expert" or "Master" or "Legendary" ? 22 : 25;
            MainScene?.SpawnManager?.SpawnHostileProjectile(
                origin, dir * 8.5f, new Color(1f, 0.38f, 0.18f), laserDamage, 0.28f, 4f, player);
        }
    }
}
