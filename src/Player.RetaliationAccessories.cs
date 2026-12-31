using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 damage-triggered accessories:
/// Player.UpdateEquips longInvince/panic/honeyCombItem/starCloakItem flags and the
/// Player.Hurt retaliation block (Panic buff 63, Honey buff 48 + bees, falling stars).
/// </summary>
public partial class Player
{
    public const float PanicBuffDurationSeconds = 480f / 60f;
    public const float HoneyBuffDurationSeconds = 300f / 60f;
    public const int RetaliationStarCloakBaseDamage = 75;
    public const int RetaliationStarCloakArmorPenetration = 25;
    public const int RetaliationStarCloakPierceHits = 2;
    public const int RetaliationStarCloakLocalHitCooldownTicks = 10;
    public const float RetaliationStarCloakSpeedPxPerTick = 23f;
    public const float RetaliationBeeBaseDamage = 13f;
    public const float RetaliationBeeStrongDamage = 18f;
    public const float RetaliationBeeHomingRangeWorld = 800f / 32f;
    public const float RetaliationBeeHomingSpeedWorld = 6f / 32f * 60f;
    public const float RetaliationWorldUnitsPerPixel = 1f / 32f;
    public const float RetaliationTicksPerSecond = 60f;

    /// <summary>Test/showcase helper: spawn every falling star at this world position.</summary>
    public Vector3 RetaliationProjectileStartOverrideForTest { get; set; }
    public bool UseRetaliationProjectileStartOverrideForTest { get; set; }
    /// <summary>Test/showcase helper: force the honeycomb bee count (-1 rolls vanilla 1-4).</summary>
    public int RetaliationBeeCountOverrideForTest { get; set; } = -1;

    public int RetaliationBeesSpawned { get; private set; }
    public int RetaliationStarsSpawned { get; private set; }
    public string LastRetaliationStarSprite { get; private set; } = string.Empty;
    public bool HasHiveBackpackEquipped => Equipment.HasHiveBackpack;
    public string StarCloakRetaliationSprite => Equipment.StarCloakRetaliationSprite ?? string.Empty;

    public bool HasLongInvince => Equipment.HasLongInvince;

    /// <summary>
    /// Vanilla Player.Hurt cooldown: 40 ticks (80 with longInvince) for normal damage,
    /// 20 ticks (40 with longInvince) when the final damage is exactly 1.
    /// InvincibilityTime is the export/test-tuned base (0.66s ~= 40 ticks).
    /// </summary>
    public float EffectiveInvincibilityTimeForDamage(int netDamage)
    {
        float baseTime = InvincibilityTime;
        if (netDamage == 1)
            baseTime *= 0.5f;
        return HasLongInvince ? baseTime * 2f : baseTime;
    }

    /// <summary>Vanilla Player.Hurt retaliation block after damage and i-frame assignment.</summary>
    private void TriggerDamageRetaliationAccessories(int netDamage)
    {
        if (netDamage <= 0 || Godmode)
            return;
        if (Equipment.HasPanicAccessory)
            ApplyBuff("Panic", PanicBuffDurationSeconds);
        if (Equipment.HasHoneyCombRetaliation)
        {
            SpawnHoneyCombBees();
            ApplyBuff("Honey", HoneyBuffDurationSeconds);
        }
        if (Equipment.StarCloakRetaliationSprite is { Length: > 0 } starSprite)
            SpawnStarCloakStars(starSprite, Equipment.StarCloakRetaliationItemId ?? "StarCloak");
    }

    private float RetaliationDifficultyMultiplier() => (_main?.WorldDifficulty ?? "Classic") switch
    {
        "Master" or "Legendary" => 3f,
        "Expert" => 2f,
        _ => 1f,
    };

    private static Color RetaliationStarBoltColor(string spriteName) => spriteName switch
    {
        "Projectile_723" => new Color(0.45f, 0.65f, 1.0f),
        "Projectile_724" => new Color(1.0f, 0.82f, 0.25f),
        "Projectile_725" => new Color(1.0f, 0.65f, 0.85f),
        "Projectile_1133" => new Color(0.45f, 0.95f, 0.55f),
        _ => new Color(1.0f, 0.92f, 0.35f),
    };

    private void SpawnStarCloakStars(string spriteName, string sourceItemId)
    {
        if (_main == null)
            return;
        int damage = (int)(RetaliationStarCloakBaseDamage * RetaliationDifficultyMultiplier());
        float speed = RetaliationStarCloakSpeedPxPerTick * RetaliationWorldUnitsPerPixel *
            RetaliationTicksPerSecond;
        Vector3 target = GlobalPosition + Vector3.Up * 0.7f;
        Color boltColor = RetaliationStarBoltColor(spriteName);
        for (int i = 0; i < 3; i++)
        {
            Vector3 start;
            if (UseRetaliationProjectileStartOverrideForTest)
            {
                start = RetaliationProjectileStartOverrideForTest;
            }
            else
            {
                // Vanilla Player.Hurt: x = position.X + rand(-400,400), y = position.Y - rand(500,800)
                // (Y down in Terraria; upward in Godot) and speed 23 px/tick toward player center.
                float x = (GD.Randf() * 2f - 1f) * (400f * RetaliationWorldUnitsPerPixel);
                float up = Mathf.Lerp(500f, 800f, GD.Randf()) * RetaliationWorldUnitsPerPixel;
                start = GlobalPosition + new Vector3(x, up, 0f);
            }
            Vector3 delta = target - start;
            Vector3 dir = delta.LengthSquared() > 0.0001f ? delta.Normalized() : Vector3.Down;
            var star = new MagicProjectile
            {
                Name = "StarCloakStar",
                Position = start,
                Velocity = dir * speed,
                Damage = damage,
                CritChance = 0,
                ApplyDamageVariance = false,
                OwnerPlayer = this,
                Kind = DamageType.Ranged,
                SpriteName = spriteName,
                SpriteFrames = 1,
                SpriteColumns = 1,
                SpriteRows = 1,
                SpritePixelWorldSize = RetaliationWorldUnitsPerPixel,
                SpriteFps = 8f,
                LifeSeconds = 10f,
                CollisionRadius = 0.55f,
                Knockback = 5f,
                PierceRemaining = RetaliationStarCloakPierceHits,
                ArmorPenetration = RetaliationStarCloakArmorPenetration,
                UsesLocalNPCImmunity = true,
                LocalHitCooldownSeconds = RetaliationStarCloakLocalHitCooldownTicks / 60f,
                DieOnTerrain = true,
                BoltColor = boltColor,
                TrailColor = new Color(boltColor.R, boltColor.G, boltColor.B, 0.45f),
                TrailIntervalSeconds = 0.05f,
                SourceItemId = sourceItemId,
            };
            _main.AddChild(star);
            star.GlobalPosition = start;
            RetaliationStarsSpawned++;
            LastRetaliationStarSprite = spriteName;
        }
    }

    private void SpawnHoneyCombBees()
    {
        if (_main == null)
            return;
        bool strongBees = Equipment.HasHiveBackpack;
        int count = 1;
        if (RetaliationBeeCountOverrideForTest >= 0)
        {
            count = Math.Max(1, RetaliationBeeCountOverrideForTest);
        }
        else
        {
            if (GD.RandRange(0, 2) == 0) count++;
            if (GD.RandRange(0, 2) == 0) count++;
            if (strongBees && GD.RandRange(0, 2) == 0) count++;
        }
        float scaledBase = (strongBees ? RetaliationBeeStrongDamage : RetaliationBeeBaseDamage) *
            RetaliationDifficultyMultiplier();
        int baseDamage = (int)scaledBase;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.7f;
        float pxTickToWorld = RetaliationWorldUnitsPerPixel * RetaliationTicksPerSecond;
        for (int i = 0; i < count; i++)
        {
            bool strong = strongBees && GD.RandRange(0, 1) == 0;
            int damage = baseDamage + (strong ? GD.RandRange(1, 3) : GD.RandRange(0, 1));
            float speedX = GD.RandRange(-35, 35) * 0.02f * pxTickToWorld;
            float speedY = GD.RandRange(-35, 35) * 0.02f * pxTickToWorld;
            var bee = new MagicProjectile
            {
                Name = "HoneyCombBee",
                Position = origin,
                Velocity = new Vector3(speedX, speedY, 0f),
                Damage = damage,
                CritChance = 0,
                ApplyDamageVariance = false,
                OwnerPlayer = this,
                Kind = DamageType.Ranged,
                SpriteName = strong ? "Projectile_566" : "Projectile_181",
                SpriteFrames = 4,
                SpriteColumns = 1,
                SpriteRows = 4,
                SpritePixelWorldSize = strong ? 0.03f : 0.04f,
                SpriteFps = 14f,
                LifeSeconds = strong ? 11f : 10f,
                CollisionRadius = strong ? 0.45f : 0.4f,
                Knockback = strong ? 0.5f : 0f,
                PierceRemaining = strong ? 4 : 3,
                BoltColor = new Color(1f, 0.82f, 0.3f),
                HomingRange = RetaliationBeeHomingRangeWorld,
                HomingSpeed = RetaliationBeeHomingSpeedWorld,
                HomingTurn = 0.10f,
                UsesStaticNPCImmunity = true,
                ImmunityKey = "Projectile_181",
                StaticHitCooldownSeconds = 10f / 60f,
                DieOnTerrain = true,
                SourceItemId = "HoneyComb",
            };
            _main.AddChild(bee);
            bee.GlobalPosition = origin;
            RetaliationBeesSpawned++;
        }
    }
}
