using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Volatile Gelatin (item 4987) and Gravity Globe (item 1131):
/// - Volatile Gelatin: Player.Update calls VolatileGelatin each tick; volatileGelatinCounter++
///   and when > 40 (41st tick) resets to 0, picks the nearest chaseable NPC within 640 px
///   with Collision.CanHit line of sight, and fires Projectile 937 from player center with
///   velocity SafeNormalize(target - player) * 12 px/tick, Y -= 1.3 px/tick, damage 65,
///   knockback 7, pierce 3, static NPC immunity 10 ticks, 60s lifetime, and gravity
///   0.07 px/tick^2 after 5 ticks.
/// - Gravity Globe: gravControl2 enables reverse_gravity flipping while not mounted
///   (Player.Update 21694-21709); removing it resets flipped gravity.
/// </summary>
public partial class Player
{
    public const float VolatileGelatinWorldUnitsPerPixel = 1f / 32f;
    public const float VolatileGelatinPxPerTickToWorld = VolatileGelatinWorldUnitsPerPixel * 60f;
    public const float VolatileGelatinSpawnSpeedPx = 12f;
    public const float VolatileGelatinUpwardBiasPx = 1.3f;
    public const int VolatileGelatinDamage = 65;
    public const float VolatileGelatinKnockback = 7f;
    public const int VolatileGelatinPierce = 3;
    public const int VolatileGelatinStaticImmunityTicks = 10;
    public const float VolatileGelatinRangePx = 640f;
    public const float VolatileGelatinGravityPxPerTick2 = 0.07f;
    public const float VolatileGelatinGravityDelayTicks = 5f;
    public const float VolatileGelatinLifetimeSeconds = 3600f / 60f;
    public const float VolatileGelatinGravityScale =
        VolatileGelatinGravityPxPerTick2 * VolatileGelatinWorldUnitsPerPixel * 3600f / 9.8f;

    public int VolatileGelatinShotsForTest { get; private set; }
    public Entity? VolatileGelatinForcedTargetForTest { get; set; }
    public bool VolatileGelatinLosRequiredForTest { get; set; } = true;
    public bool HasGravityGlobeAccessory => Equipment.HasAccessory("GravityGlobe");
    public bool HasVolatileGelatinEquipped => Equipment.HasAccessory("VolatileGelatin");

    /// <summary>Deterministic test hook: advance vanilla VolatileGelatin tick counter by seconds.</summary>
    public void AdvanceVolatileGelatinForTest(float seconds) => UpdateVolatileGelatin(seconds);

    /// <summary>Test hook: reset Volatile Gelatin counter and projectile counter.</summary>
    public void ResetVolatileGelatinStateForTest()
    {
        _volatileGelatinTicks = 0f;
        VolatileGelatinShotsForTest = 0;
        VolatileGelatinForcedTargetForTest = null;
        VolatileGelatinLosRequiredForTest = true;
    }

    private void SpawnVolatileGelatinBall(Vector3 origin, Vector3 targetCenter)
    {
        if (_main == null) return;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.000001f) return;
        Vector3 dir = aim.Normalized();
        float speed = VolatileGelatinSpawnSpeedPx * VolatileGelatinPxPerTickToWorld;
        float upward = VolatileGelatinUpwardBiasPx * VolatileGelatinPxPerTickToWorld;
        var ball = new MagicProjectile
        {
            Name = "VolatileGelatinBall",
            Velocity = dir * speed + Vector3.Up * upward,
            Damage = VolatileGelatinDamage,
            Knockback = VolatileGelatinKnockback,
            PierceRemaining = VolatileGelatinPierce,
            UsesStaticNPCImmunity = true,
            ImmunityKey = "VolatileGelatin937",
            StaticHitCooldownSeconds = VolatileGelatinStaticImmunityTicks / 60f,
            GravityScale = VolatileGelatinGravityScale,
            GravityDelaySeconds = VolatileGelatinGravityDelayTicks / 60f,
            LifeSeconds = VolatileGelatinLifetimeSeconds,
            DieOnTerrain = true,
            BoltColor = new Color(0.42f, 0.72f, 1f),
            Kind = DamageType.Ranged,
            OwnerPlayer = this,
            SpriteName = "Projectile_937",
            SpriteFrames = 1,
            SpritePixelWorldSize = VolatileGelatinWorldUnitsPerPixel,
            SpriteFps = 8f,
            CollisionRadius = 0.22f,
            SourceItemId = "VolatileGelatin",
        };
        _main.AddChild(ball);
        ball.GlobalPosition = origin;
        VolatileGelatinShotsForTest++;
    }
}
