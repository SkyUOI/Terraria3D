using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 1014 (Life Crystal Boulder), spawned by WorldGen.KillTile case 665
/// when a placed Life Crystal Boulder tile breaks (including falling-sand AI_010).
/// 2D→3D mapping:
/// - Vanilla stats: width/height 31 px, damage 70, knockback 10, penetrate -1,
///   timeLeft 3600 ticks (60 s), friendly + hostile trap projectile, aiStyle 25.
/// - AI_025: gravity 0.3 px/tick², max fall 16 px/tick; rolls horizontally up to
///   7 px/tick (acceleration 0.05 px/tick² while falling <= 6 px/tick). Floors bounce
///   at -0.2x only when impact speed exceeds 5 px/tick; any horizontal wall hit kills it.
/// - 2D X maps to world X (the 2x2 placeable footprint keeps Z fixed). Roll direction
///   picks away from the first solid wall within 3 tiles on either side, otherwise
///   +X for even anchor tile X and -X for odd (vanilla center parity rule).
/// - Kill plays SoundID.Dig, bursts 30 Dust ID 12 puffs, and drops one Life Crystal (item 29).
/// - Sprite uses the 32x374 Projectile_1014 sheet (11 rows of 32x34); vanilla cycles
///   tileFrame[665] = tileFrame[12] across 10 frames every 6 ticks (10 fps).
/// </summary>
internal static class LifeCrystalBoulderProjectile
{
    public const string GroupName = "life_crystal_boulder";
    public const int VanillaProjectileId = 1014;
    public const int Damage = 70;
    public const float Knockback = 10f;
    public const float LifetimeSeconds = 3600f / 60f;
    /// <summary>Terraria tile/pixel density: 16 px = 0.5 world units.</summary>
    public const float PixelWorldSize = 0.03125f;
    public const float PixelSpeedPerTick = PixelWorldSize * 60f;
    public const float GravityPxPerTick2 = 0.3f;
    public const float GravityScale = GravityPxPerTick2 * 3600f * PixelWorldSize / 9.8f;
    public const float MaxFallSpeedPxPerTick = 16f;
    public const float RollAccelerationPxPerTick2 = 0.05f;
    public const float InitialRollSpeedPxPerTick = 0.5f;
    public const float MaxRollSpeedPxPerTick = 7f;
    public const float RollAccelerationMaxFallSpeedPxPerTick = 6f;
    public const float BounceMinSpeedPxPerTick = 5f;
    public const float BounceDamping = 0.2f;
    public const int SpriteFrames = 10;
    public const int SpriteSheetRows = 11;
    public const float SpriteFps = 10f;
    public const int DeathDustId = 12;
    public const int DeathDustCount = 30;
    public const string DeathSoundName = "Dig_0";
    public const string KillDropItemId = "LifeCrystal";

    public static MagicProjectile? Spawn(
        Main? main,
        Vector3 worldPosition,
        Player? owner = null,
        Vector3I? footprintOrigin = null)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) || !main.IsInsideTree()) return null;
        int direction = footprintOrigin.HasValue
            ? ChooseRollDirection(main, footprintOrigin.Value)
            : ChooseRollDirection(main, worldPosition);
        var projectile = new MagicProjectile
        {
            Name = "LifeCrystalBoulder1014",
            Damage = Damage,
            Knockback = Knockback,
            Kind = DamageType.Melee,
            PierceRemaining = int.MaxValue,
            LifeSeconds = LifetimeSeconds,
            GravityScale = GravityScale,
            MaxFallSpeed = MaxFallSpeedPxPerTick * PixelSpeedPerTick,
            BounceOnTerrain = true,
            MaxTerrainBounces = -1,
            TerrainBounceDamping = BounceDamping,
            TerrainBounceMinSpeedPx = BounceMinSpeedPxPerTick,
            TerrainBounceStrictThreshold = true,
            TerrainBounceSoundName = DeathSoundName,
            KillOnSideTerrainHit = true,
            HorizontalRollAccelerationPx = RollAccelerationPxPerTick2,
            HorizontalRollMaxSpeedPx = MaxRollSpeedPxPerTick,
            HorizontalRollMaxYVelocityPx = RollAccelerationMaxFallSpeedPxPerTick,
            SpriteName = "Projectile_1014",
            SpriteFrames = SpriteFrames,
            SpriteColumns = 1,
            SpriteRows = SpriteSheetRows,
            SpriteColumnMajor = false,
            SpritePixelWorldSize = PixelWorldSize,
            SpriteFps = SpriteFps,
            BoltColor = new Color(0.95f, 0.35f, 0.45f),
            CollisionRadius = 31f * PixelWorldSize * 0.5f,
            FinishDustId = DeathDustId,
            FinishDustCount = DeathDustCount,
            FinishSoundName = DeathSoundName,
            FinishDropItemId = KillDropItemId,
            Velocity = new Vector3(direction * InitialRollSpeedPxPerTick * PixelSpeedPerTick, 0f, 0f),
        };
        projectile.OwnerPlayer = owner;
        projectile.AddToGroup(GroupName);
        main.AddChild(projectile);
        projectile.GlobalPosition = worldPosition;
        return projectile;
    }

    /// <summary>
    /// Vanilla AI_025 wall sensing: inspect solid cells 1..3 tiles left/right on both
    /// boulder rows, preferring +X if the left wall is found first, otherwise +X for
    /// even tile X and -X for odd.
    /// </summary>
    public static int ChooseRollDirection(Main main, Vector3I origin)
    {
        for (int distance = 1; distance <= 3; distance++)
        {
            bool leftSolid = SolidAt(main, origin.X - distance, origin.Y, origin.Z) ||
                SolidAt(main, origin.X - distance, origin.Y + 1, origin.Z);
            if (leftSolid) return 1;
            bool rightSolid = SolidAt(main, origin.X + 1 + distance, origin.Y, origin.Z) ||
                SolidAt(main, origin.X + 1 + distance, origin.Y + 1, origin.Z);
            if (rightSolid) return -1;
        }
        return ((origin.X % 2) + 2) % 2 == 0 ? 1 : -1;
    }

    private static int ChooseRollDirection(Main main, Vector3 worldPosition)
    {
        Vector3 local = main.Terrain != null
            ? main.Terrain.ToLocal(worldPosition)
            : worldPosition / Constants.BlockSize;
        var origin = new Vector3I(
            Mathf.RoundToInt(local.X) - 1,
            Mathf.RoundToInt(local.Y) - 1,
            Mathf.FloorToInt(local.Z));
        return ChooseRollDirection(main, origin);
    }

    private static bool SolidAt(Main main, int x, int y, int z) =>
        Blocks.IsSolidModel(main.GetVoxelModel(new Vector3I(x, y, z)));
}
