using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 1047 (Rainbow Boulder), spawned by WorldGen.KillTile case 711
/// when a placed Rainbow Boulder tile breaks (and by the friendly pet mirror 1090).
/// 2D→3D mapping:
/// - Vanilla stats: width/height 31 px, damage 100, knockback 10, penetrate -1,
///   timeLeft 3600 ticks (60 s), ignoreWater, AI_025 gravity 0.6 px/tick², bounce
///   damping 0.95 above 1 px/tick and SoundID.RainbowBoulder above 5 px/tick impact.
/// - 3D equivalent: 2x2 placeable RainbowBoulder becomes a bouncing MagicProjectile
///   using the 100-frame 5x20 column-major Projectile_1047 sheet, rolls away from the
///   breaker, and performs vanilla smart bounce on terrain impact: nearest enemy,
///   else nearest placed chest treasure, else the player within 3000 px. While any
///   instance is in the <see cref="GroupName"/> group, Main.UpdateAudio's Rainbow
///   Boulder cue (Music_102 then Music_103) is active.
/// </summary>
internal static class RainbowBoulderProjectile
{
    public const string GroupName = "rainbow_boulder";
    public const int VanillaProjectileId = 1047;
    public const int Damage = 100;
    public const float Knockback = 10f;
    public const float LifetimeSeconds = 3600f / 60f;
    /// <summary>Terraria tile/pixel density: 16 px = 0.5 world units.</summary>
    public const float PixelWorldSize = 0.03125f;
    /// <summary>3D mapping: horizontal roll speed away from the breaker (~6 px/tick).</summary>
    public const float RollSpeed = 6f * PixelWorldSize * 60f;
    /// <summary>Vanilla AI_025 gravity 0.6 px/tick² converted to world units/sec².</summary>
    public const float GravityUnitsPerSecondSquared = 0.6f * PixelWorldSize * 3600f;
    /// <summary>MagicProjectile applies 9.8 * GravityScale units/sec².</summary>
    public const float GravityScale = GravityUnitsPerSecondSquared / 9.8f;
    public const float TerrainBounceDamping = 0.95f;
    /// <summary>Projectile.RainbowBoulder_CheckBounce: bounce sound only above 5 px/tick.</summary>
    public const float TerrainBounceSoundMinSpeedPx = 5f;
    public const float SmartBounceEnemyRange = 24f;
    public const float SmartBounceTreasureRange = 24f;
    public const float SmartBouncePlayerRange = 93.75f;
    public const int SpriteFrames = 100;
    public const int SpriteColumns = 5;
    public const int SpriteRows = 20;
    /// <summary>Projectile.cs increments frameCounter every 2 ticks at 60 Hz.</summary>
    public const float SpriteFps = 30f;

    public static MagicProjectile? Spawn(Main? main, Vector3 worldPosition, Player? owner = null)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) || !main.IsInsideTree()) return null;
        Vector3 direction = Vector3.Forward;
        if (owner != null && GodotObject.IsInstanceValid(owner))
        {
            Vector3 away = worldPosition - owner.GlobalPosition;
            away.Y = 0f;
            if (away.LengthSquared() > 0.01f)
                direction = away.Normalized();
        }
        var projectile = new MagicProjectile
        {
            Name = "RainbowBoulder1047",
            Damage = Damage,
            Kind = DamageType.Melee,
            PierceRemaining = int.MaxValue,
            LifeSeconds = LifetimeSeconds,
            GravityScale = GravityScale,
            GravityDelaySeconds = 0f,
            BounceOnTerrain = true,
            MaxTerrainBounces = -1,
            TerrainBounceDamping = TerrainBounceDamping,
            TerrainBounceSoundName = "rainbow_boulder",
            TerrainBounceSoundMinSpeedPx = TerrainBounceSoundMinSpeedPx,
            RainbowBoulderSmartBounce = true,
            SmartBounceEnemyRange = SmartBounceEnemyRange,
            SmartBounceTreasureRange = SmartBounceTreasureRange,
            SmartBouncePlayerRange = SmartBouncePlayerRange,
            SpriteName = "Projectile_1047",
            SpriteFrames = SpriteFrames,
            SpriteColumns = SpriteColumns,
            SpriteRows = SpriteRows,
            SpriteColumnMajor = true,
            SpritePixelWorldSize = PixelWorldSize,
            SpriteFps = SpriteFps,
            BoltColor = new Color(1f, 0.55f, 0.9f),
            CollisionRadius = 0.55f,
            Velocity = direction * RollSpeed,
        };
        projectile.OwnerPlayer = owner;
        projectile.AddToGroup(GroupName);
        main.AddChild(projectile);
        projectile.GlobalPosition = worldPosition;
        return projectile;
    }
}
