using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla WorldGen.KillTile / Check2x2 boulder family (TileID.Sets.Boulders) projectile
/// spawner. Breaking or unsupporting a placed 2x2 boulder never drops the boulder item
/// (KillTile_GetItemDrops case 138/484/664/665/711-716 returns dropItem 0); it turns into
/// the matching rolling hazard at the 2x2 footprint center (Check2x2 lines 41424-41458):
///   138 Boulder           -> Projectile 99   (RockGolemBoulderProjectile)
///   484 Rolling Cactus    -> Projectile 727  (damage 35, knockback 10)
///   664 Bouncy Boulder    -> Projectile 1013 (damage 70, knockback 10)
///   665 Life Crystal      -> Projectile 1014 (LifeCrystalBoulderProjectile)
///   711 Rainbow Boulder   -> Projectile 1047 (RainbowBoulderProjectile)
///   712 Poulder           -> Projectile 1048 (damage 50, knockback 10)
///   713 Lava Boulder      -> Projectile 1053 (damage 70, knockback 10)
///   714 Spider Boulder    -> Projectile 1054 (damage 50, knockback 10, 300-tick life)
///   715 Ghoulder          -> Projectile 1055 (damage 70, knockback 10, 900-tick life)
///   716 Pet Boulder       -> Projectile 1057 (damage 70, knockback 10)
/// Shared vanilla Projectile.Defaults stats: 31x31 px hitbox, aiStyle 25, friendly + hostile
/// trap, penetrate -1, 3600-tick life unless noted. AI_025 physics: gravity 0.3 px/tick²,
/// max fall 16 px/tick, horizontal roll acceleration 0.05 px/tick² capped at 7 px/tick while
/// falling at &lt;= 6 px/tick, initial 0.5 px/tick roll chosen from walls (1..3 tiles) or
/// anchor X parity, floor bounce -0.2x above 5 px/tick, side wall kills.
/// 2D->3D mapping / documented approximations for the variants that do not yet have a
/// dedicated projectile class: Projectile 727/1013/1048/1053/1054/1055/1057 reuse
/// MagicProjectile's AI_025 rolling-boulder mover with vanilla damage/knockback/lifetime,
/// bounce damping, bounce count / final dust / finish sound / finish drop. Not yet ported:
/// 727 shard children (763), 1013/1048/1054 per-speed damping tables (single base damping
/// used), 1053 OnFire + wet explosion, 1054 cobweb placement, 1055 jump-homing phase and
/// 1057 pet item drop (that furniture model is not implemented in the project yet).
/// </summary>
internal static class BoulderProjectile
{
    public const string GroupName = "boulder_projectile";
    public const float PixelWorldSize = 0.03125f;
    public const float PxPerTickToWorld = PixelWorldSize * 60f;
    /// <summary>Vanilla AI_025 gravity 0.3 px/tick² as MagicProjectile GravityScale.</summary>
    public const float GravityScale = 0.3f * 3600f * PixelWorldSize / 9.8f;
    public const float MaxFallSpeedPxPerTick = 16f;
    public const float RollAccelerationPxPerTick2 = 0.05f;
    public const float InitialRollSpeedPxPerTick = 0.5f;
    public const float MaxRollSpeedPxPerTick = 7f;
    public const float RollAccelerationMaxFallSpeedPxPerTick = 6f;
    public const float BounceMinSpeedPxPerTick = 5f;
    public const float BoulderRadius = 31f * PixelWorldSize * 0.5f;

    private readonly record struct Variant(
        int Damage,
        float Knockback,
        float LifetimeSeconds,
        float BounceDamping,
        bool SideKills,
        bool RollAccelerates,
        int MaxBounces,
        int SpriteFrames,
        float SpriteFps,
        int FinishDustId,
        int FinishDustCount,
        string FinishSoundName,
        string FinishDropItemId,
        Color BoltColor);

    private static Variant? VariantFor(int projectileId) => projectileId switch
    {
        // Projectile 727 Rolling Cactus: damage 35, kb 10, floor bounce *0.65 above 5 px/tick,
        // side wall kill, 30 dust 40, Dig_0.
        727 => new(35, 10f, 60f, 0.65f, SideKills: true, RollAccelerates: true, MaxBounces: -1,
            SpriteFrames: 1, SpriteFps: 1f, FinishDustId: 40, FinishDustCount: 30,
            FinishSoundName: "Dig_0", FinishDropItemId: "", BoltColor: new Color(0.55f, 0.72f, 0.25f)),
        // Projectile 1013 Bouncy Boulder: damage 70, kb 10, bounces on both axes (base damping
        // 0.95), killed by velocity.Length() < 0.1 after 50 ticks or > 20 counted bounces.
        1013 => new(70, 10f, 60f, 0.95f, SideKills: false, RollAccelerates: false, MaxBounces: 20,
            SpriteFrames: 1, SpriteFps: 1f, FinishDustId: 243, FinishDustCount: 30,
            FinishSoundName: "Dig_0", FinishDropItemId: "", BoltColor: new Color(0.95f, 0.45f, 0.65f)),
        // Projectile 1048 Poulder: damage 50, kb 10, both-axis bounce base damping 0.75,
        // localAI[1] += 3 per bounce and killed above 20 (7 bounces), 30 dust 322, Item_16.
        1048 => new(50, 10f, 60f, 0.75f, SideKills: false, RollAccelerates: false, MaxBounces: 7,
            SpriteFrames: 1, SpriteFps: 1f, FinishDustId: 322, FinishDustCount: 30,
            FinishSoundName: "Item_16", FinishDropItemId: "", BoltColor: new Color(0.55f, 0.38f, 0.2f)),
        // Projectile 1053 Lava Boulder: damage 70, kb 10, floor bounce *0.2 above 5 px/tick,
        // side wall kill, lava dust (31 x25 + 6), Item_14 explosion sound.
        1053 => new(70, 10f, 60f, 0.2f, SideKills: true, RollAccelerates: true, MaxBounces: -1,
            SpriteFrames: 1, SpriteFps: 1f, FinishDustId: 31, FinishDustCount: 25,
            FinishSoundName: "Item_14", FinishDropItemId: "", BoltColor: new Color(1f, 0.4f, 0.1f)),
        // Projectile 1054 Spider Boulder: timeLeft 300 ticks (5 s), damage 50, kb 10, both-axis
        // bounce base damping 0.6, killed after a second side bounce (localAI[1] > 1),
        // 20 dust 30, NPCHit29 (canonical NPC_Hit_29).
        1054 => new(50, 10f, 300f / 60f, 0.6f, SideKills: false, RollAccelerates: false, MaxBounces: 2,
            SpriteFrames: 1, SpriteFps: 1f, FinishDustId: 30, FinishDustCount: 20,
            FinishSoundName: "NPC_Hit_29", FinishDropItemId: "", BoltColor: new Color(0.75f, 0.75f, 0.8f)),
        // Projectile 1055 Ghoulder: timeLeft 900 ticks (15 s), damage 70, kb 10, floor bounce
        // *0.2 above 5 px/tick, 50 dust 192, NPCDeath6 (canonical NPC_Killed_6), 10-frame 34x340 sheet.
        1055 => new(70, 10f, 900f / 60f, 0.2f, SideKills: true, RollAccelerates: true, MaxBounces: -1,
            SpriteFrames: 10, SpriteFps: 8f, FinishDustId: 192, FinishDustCount: 50,
            FinishSoundName: "NPC_Killed_6", FinishDropItemId: "", BoltColor: new Color(0.8f, 0.8f, 0.8f)),
        // Projectile 1057 Pet Boulder: damage 70, kb 10, killed on terrain impact and drops
        // ItemID.BoulderPet (5523), Dig_0 and no dust. Placed model 716 is not implemented yet.
        1057 => new(70, 10f, 60f, 0.2f, SideKills: true, RollAccelerates: true, MaxBounces: 0,
            SpriteFrames: 1, SpriteFps: 1f, FinishDustId: -1, FinishDustCount: 0,
            FinishSoundName: "Dig_0", FinishDropItemId: "BoulderPet", BoltColor: new Color(0.8f, 0.55f, 0.3f)),
        _ => null,
    };

    public static Node3D? Spawn(Main? main, string? furnitureId, Vector3 worldPosition,
        Player? owner = null, Vector3I? footprintOrigin = null)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) || !main.IsInsideTree()) return null;
        int projectileId = MiningSystem.BoulderProjectileIdForFurniture(furnitureId);
        Node3D? spawned = projectileId switch
        {
            99 => RockGolemBoulderProjectile.Spawn(main, owner, worldPosition),
            1014 => LifeCrystalBoulderProjectile.Spawn(main, worldPosition, owner, footprintOrigin),
            1047 => RainbowBoulderProjectile.Spawn(main, worldPosition + Vector3.Up * 0.35f, owner),
            _ => SpawnVanillaRoll(main, projectileId, worldPosition, owner, footprintOrigin),
        };
        spawned?.AddToGroup(GroupName);
        return spawned;
    }

    private static Node3D? SpawnVanillaRoll(Main main, int projectileId, Vector3 worldPosition,
        Player? owner, Vector3I? footprintOrigin)
    {
        if (VariantFor(projectileId) is not { } variant) return null;
        int direction = footprintOrigin.HasValue
            ? LifeCrystalBoulderProjectile.ChooseRollDirection(main, footprintOrigin.Value)
            : 1;
        string finishSound = !string.IsNullOrEmpty(variant.FinishSoundName) &&
            LocalAssets.Sound(variant.FinishSoundName) != null
            ? variant.FinishSoundName
            : string.Empty;
        var projectile = new MagicProjectile
        {
            Name = $"Boulder{projectileId}",
            Damage = variant.Damage,
            Knockback = variant.Knockback,
            Kind = DamageType.Melee,
            PierceRemaining = int.MaxValue,
            LifeSeconds = variant.LifetimeSeconds,
            GravityScale = GravityScale,
            MaxFallSpeed = MaxFallSpeedPxPerTick * PxPerTickToWorld,
            BounceOnTerrain = true,
            MaxTerrainBounces = variant.MaxBounces,
            TerrainBounceDamping = variant.BounceDamping,
            TerrainBounceMinSpeedPx = BounceMinSpeedPxPerTick,
            TerrainBounceStrictThreshold = true,
            TerrainBounceSoundName = "Dig_0",
            TerrainBounceSoundMinSpeedPx = BounceMinSpeedPxPerTick,
            KillOnSideTerrainHit = variant.SideKills,
            HorizontalRollAccelerationPx = variant.RollAccelerates ? RollAccelerationPxPerTick2 : 0f,
            HorizontalRollMaxSpeedPx = MaxRollSpeedPxPerTick,
            HorizontalRollMaxYVelocityPx = RollAccelerationMaxFallSpeedPxPerTick,
            SpriteName = $"Projectile_{projectileId}",
            SpriteFrames = variant.SpriteFrames,
            SpriteColumns = 1,
            SpriteRows = variant.SpriteFrames,
            SpriteColumnMajor = false,
            SpritePixelWorldSize = PixelWorldSize,
            SpriteFps = variant.SpriteFps,
            BoltColor = variant.BoltColor,
            CollisionRadius = BoulderRadius,
            FinishDustId = variant.FinishDustId,
            FinishDustCount = variant.FinishDustCount,
            FinishSoundName = finishSound,
            FinishDropItemId = variant.FinishDropItemId,
            Velocity = new Vector3(direction * InitialRollSpeedPxPerTick * PxPerTickToWorld, 0f, 0f),
        };
        projectile.OwnerPlayer = owner;
        main.AddChild(projectile);
        projectile.GlobalPosition = worldPosition;
        return projectile;
    }
}
