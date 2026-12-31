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
    public const int ManaCloakStarProcDamage = 100;
    public const int ManaCloakProcCooldownTicks = 300;
    public const int ManaCloakStarArmorPenetration = 25;
    public const int ManaCloakStarPierceHits = 2;
    public const int ManaCloakStarLocalHitCooldownTicks = 10;
    public const float ManaCloakStarSpeedPxPerTick = 23f;
    public const float PoisonBarbArrowDebuffSeconds = 90f / 60f;
    public const float HoneyedBarbBaseChance = 0.2f;
    public const float HoneyedBarbBeePenaltyPerOwned = 0.02f;
    public const int HoneyedBarbBeePenetration = 2;

    /// <summary>Test/showcase helper: spawn every falling star at this world position.</summary>
    public Vector3 RetaliationProjectileStartOverrideForTest { get; set; }
    public bool UseRetaliationProjectileStartOverrideForTest { get; set; }
    /// <summary>Test/showcase helper: force the honeycomb bee count (-1 rolls vanilla 1-4).</summary>
    public int RetaliationBeeCountOverrideForTest { get; set; } = -1;
    /// <summary>Test/showcase helper: force the Sweet Barb arrow hit proc roll (-1 random).</summary>
    public float HoneyedBarbProcRollOverrideForTest { get; set; } = -1f;
    /// <summary>Test/showcase helper: override the ManaCloak proc star spawn position.</summary>
    public Vector3 ManaCloakStarStartOverrideForTest { get; set; }
    public bool UseManaCloakStarStartOverrideForTest { get; set; }

    public int RetaliationBeesSpawned { get; private set; }
    public int RetaliationStarsSpawned { get; private set; }
    public string LastRetaliationStarSprite { get; private set; } = string.Empty;
    public int ManaCloakStarsSpawned { get; private set; }
    public int ArrowPoisonProcs { get; private set; }
    public int HoneyedBarbProcs { get; private set; }
    public int HoneyedBarbBeesSpawned { get; private set; }
    public int ManaCloakProcCooldownRemainingTicks => _manaCloakProcCooldownTicks;
    public bool HasHiveBackpackEquipped => Equipment.HasHiveBackpack;
    public bool HasManaCloakEquipped => Equipment.HasAccessory("ManaCloak");
    public bool HasPoisonBarbEquipped => Equipment.HasPoisonBarb;
    public bool HasHoneyedBarbEquipped => Equipment.HasHoneyedBarb;
    public int AccessoryArmorPenetrationBonus => Equipment.AccessoryArmorPenetration;
    public string StarCloakRetaliationSprite => Equipment.StarCloakRetaliationSprite ?? string.Empty;

    private int _manaCloakProcCooldownTicks;
    private float _manaCloakCooldownAccumulator;

    public bool HasLongInvince => Equipment.HasLongInvince;

    public void ResetManaCloakCooldownForTest()
    {
        _manaCloakProcCooldownTicks = 0;
        _manaCloakCooldownAccumulator = 0f;
    }

    public void SetManaCloakCooldownTicksForTest(int ticks)
    {
        _manaCloakProcCooldownTicks = Math.Max(0, ticks);
        _manaCloakCooldownAccumulator = 0f;
    }

    private void TickRetaliationAccessoryCooldowns(float dt)
    {
        if (_manaCloakProcCooldownTicks <= 0)
        {
            _manaCloakCooldownAccumulator = 0f;
            return;
        }
        _manaCloakCooldownAccumulator += Math.Max(0f, dt) * 60f;
        int wholeTicks = (int)_manaCloakCooldownAccumulator;
        if (wholeTicks <= 0) return;
        _manaCloakCooldownAccumulator -= wholeTicks;
        _manaCloakProcCooldownTicks = Math.Max(0, _manaCloakProcCooldownTicks - wholeTicks);
    }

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
        TriggerBrainOfConfusionRetaliation(netDamage);
        if (Equipment.HasHoneyCombRetaliation)
        {
            SpawnHoneyCombBees();
            ApplyBuff("Honey", HoneyBuffDurationSeconds);
        }
        if (Equipment.StarCloakRetaliationSprite is { Length: > 0 } starSprite)
            SpawnStarCloakStars(starSprite, Equipment.StarCloakRetaliationItemId ?? "StarCloak");
    }

    /// <summary>Vanilla Projectile.OnHitNPC magic + ManaCloak magic-hit 723 star proc.</summary>
    public bool TrySpawnManaCloakStarProc(Vector3 hitPosition)
    {
        if (!Equipment.HasAccessory("ManaCloak") || _manaCloakProcCooldownTicks > 0 || _main == null)
            return false;
        _manaCloakProcCooldownTicks = ManaCloakProcCooldownTicks;
        _manaCloakCooldownAccumulator = 0f;
        Vector3 target = hitPosition;
        Vector3 start;
        if (UseManaCloakStarStartOverrideForTest)
        {
            start = ManaCloakStarStartOverrideForTest;
        }
        else
        {
            float x = (GD.Randf() * 2f - 1f) * (400f * RetaliationWorldUnitsPerPixel);
            float up = Mathf.Lerp(500f, 800f, GD.Randf()) * RetaliationWorldUnitsPerPixel;
            start = hitPosition + new Vector3(x, up, 0f);
        }
        Vector3 delta = target - start;
        Vector3 dir = delta.LengthSquared() > 0.0001f ? delta.Normalized() : Vector3.Down;
        float speed = ManaCloakStarSpeedPxPerTick * RetaliationWorldUnitsPerPixel *
            RetaliationTicksPerSecond;
        Color boltColor = RetaliationStarBoltColor("Projectile_723");
        // Vanilla Projectile 723 spawned from Projectile.OnHitNPC carries ai[2]=1,
        // so its Kill drops ManaCloakStar (item 4143) for local players.
        var star = new MagicProjectile
        {
            Name = "ManaCloakStar",
            Position = start,
            Velocity = dir * speed,
            Damage = ManaCloakStarProcDamage,
            CritChance = 0,
            ApplyDamageVariance = false,
            OwnerPlayer = this,
            Kind = DamageType.Ranged,
            SpriteName = "Projectile_723",
            SpriteFrames = 1,
            SpriteColumns = 1,
            SpriteRows = 1,
            SpritePixelWorldSize = RetaliationWorldUnitsPerPixel,
            SpriteFps = 8f,
            LifeSeconds = 10f,
            CollisionRadius = 0.55f,
            Knockback = 5f,
            PierceRemaining = ManaCloakStarPierceHits,
            ArmorPenetration = ManaCloakStarArmorPenetration,
            UsesLocalNPCImmunity = true,
            LocalHitCooldownSeconds = ManaCloakStarLocalHitCooldownTicks / 60f,
            DieOnTerrain = true,
            BoltColor = boltColor,
            TrailColor = new Color(boltColor.R, boltColor.G, boltColor.B, 0.45f),
            TrailIntervalSeconds = 0.05f,
            SourceItemId = "ManaCloakProc",
            FinishDropItemId = "ManaCloakStar",
        };
        _main.AddChild(star);
        star.GlobalPosition = start;
        ManaCloakStarsSpawned++;
        return true;
    }

    /// <summary>
    /// Vanilla Projectile.StatusNPC / Projectile.OnHitNPC arrow accessory procs for
    /// Poison Barb (Poisoned 90 ticks) and Sweet Barb honeyed barb bee burst.
    /// </summary>
    public void ApplyArrowAccessoryOnHit(Entity target, int damage, Vector3 hitPosition)
    {
        if (target == null || !GodotObject.IsInstanceValid(target))
            return;
        if (Equipment.HasPoisonBarb)
        {
            target.ApplyEntityDebuff("Poisoned", PoisonBarbArrowDebuffSeconds);
            ArrowPoisonProcs++;
        }
        if (Equipment.HasHoneyedBarb)
        {
            int ownedBees = CountOwnedBeeProjectiles();
            float chance = HoneyedBarbBaseChance - HoneyedBarbBeePenaltyPerOwned * ownedBees;
            float roll = HoneyedBarbProcRollOverrideForTest >= 0f
                ? HoneyedBarbProcRollOverrideForTest
                : GD.Randf();
            if (chance > 0f && roll < chance)
                SpawnHoneyedBarbBees(hitPosition, damage);
        }
    }

    private int CountOwnedBeeProjectiles()
    {
        int count = 0;
        var tree = GetTree();
        if (tree == null) return 0;
        foreach (Node node in tree.GetNodesInGroup("magic_projectile"))
        {
            if (node is not MagicProjectile bee || bee.Finished ||
                bee.IsQueuedForDeletion() || bee.OwnerPlayer != this)
                continue;
            if (bee.SpriteName is "Projectile_181" or "Projectile_566")
                count++;
        }
        return count;
    }

    private void SpawnHoneyedBarbBees(Vector3 hitPosition, int hitDamage)
    {
        if (_main == null) return;
        bool strongBees = Equipment.HasHiveBackpack;
        int baseDamage = (int)(hitDamage * 0.05f) + 4;
        float pxTickToWorld = RetaliationWorldUnitsPerPixel * RetaliationTicksPerSecond;
        int spawned = 0;
        for (int i = 0; i < 6; i++)
        {
            // Vanilla: for (int num71 = 0; num71 < 6; num71++) if (num71 % 2 != 1 || Main.rand.Next(3) == 0)
            if (i % 2 == 1 && GD.RandRange(0, 2) != 0) continue;
            bool strong = strongBees && GD.RandRange(0, 1) == 0;
            int damage = baseDamage + (strong ? GD.RandRange(1, 3) : GD.RandRange(0, 1));
            float angle = GD.Randf() * Mathf.Tau;
            float radius = GD.Randf() * 8f * RetaliationWorldUnitsPerPixel;
            Vector3 origin = hitPosition + new Vector3(
                Mathf.Cos(angle) * radius, (GD.Randf() * 2f - 1f) * radius,
                Mathf.Sin(angle) * radius);
            float speedX = GD.RandRange(-35, 35) * 0.02f * pxTickToWorld;
            float speedY = GD.RandRange(-35, 35) * 0.02f * pxTickToWorld;
            float speedZ = GD.RandRange(-35, 35) * 0.02f * pxTickToWorld;
            SpawnRetaliationBee(origin, new Vector3(speedX, speedY, speedZ), damage, strong,
                HoneyedBarbBeePenetration, "SweetBarb", "HoneyedBarbBee");
            HoneyedBarbBeesSpawned++;
            spawned++;
        }
        if (spawned > 0)
            HoneyedBarbProcs++;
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
            SpawnRetaliationBee(origin, new Vector3(speedX, speedY, 0f), damage, strong,
                strong ? 4 : 3, "HoneyComb", "HoneyCombBee");
            RetaliationBeesSpawned++;
        }
    }

    private MagicProjectile SpawnRetaliationBee(Vector3 origin, Vector3 velocity, int damage,
        bool strong, int pierce, string sourceItemId, string name)
    {
        var bee = new MagicProjectile
        {
            Name = name,
            Position = origin,
            Velocity = velocity,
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
            PierceRemaining = pierce,
            BoltColor = new Color(1f, 0.82f, 0.3f),
            HomingRange = RetaliationBeeHomingRangeWorld,
            HomingSpeed = RetaliationBeeHomingSpeedWorld,
            HomingTurn = 0.10f,
            UsesStaticNPCImmunity = true,
            ImmunityKey = "Projectile_181",
            StaticHitCooldownSeconds = 10f / 60f,
            DieOnTerrain = true,
            SourceItemId = sourceItemId,
        };
        _main!.AddChild(bee);
        bee.GlobalPosition = origin;
        return bee;
    }
}
