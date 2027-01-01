using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 hardmode dungeon biome-chest weapons:
/// - Rainbow Gun (Item 1260): magic, mana 20, useTime/useAnimation 40, damage 45,
///   knockBack 2.5, shootSpeed 16, shoot 250. Player.cs 39152 kills existing owner
///   Projectile 250/251 before spawning; SpawnRainbowGun handles Projectile 250 and
///   its persistent 251 trail field.
/// - Vampire Knives (Item 1569): melee, autoReuse, useStyle 1, useTime/useAnimation 16,
///   damage 29, knockBack 2.75, shootSpeed 15, shoot 304, noMelee/noUseGraphic.
///   Player.cs 39992: throws 4 knives + 1 with 1/2, 1/4, 1/8, 1/16 chance; knife i adds
///   rand(-35,36) * 0.05 * i to each velocity axis before normalizing back to speed.
///   Projectile 304 heals 7.5% of actual damage through the vanilla lifeSteal pool:
///   on Expert/Master the pool caps at 70 and regenerates +0.5/tick; otherwise caps at
///   80 and regenerates +0.6/tick (Player.cs 19873). Heals are delivered by Projectile
///   305 fly-back orbs; Moon Bite blocks both spawning and collection.
/// - Scourge of the Corruptor (Item 1571): melee, autoReuse, useStyle 5, useTime 20,
///   damage 70, knockBack 5, shootSpeed 14, shoot 306, noMelee/noUseGraphic. Launches
///   Projectile 306 (extraUpdates 1) which bursts into Projectile 307 tiny homing
///   eaters on death with damage*0.75 and (int)(knockBack*0.35) (Projectile.cs 65872).
/// Both thrown-melee items scale cooldown/animation by item prefix + equipment melee
/// speed, and projectile speed by equipment melee speed (ItemCheck_Shoot divides melee
/// shootSpeed by meleeSpeed; neither 304 nor 306 is in NoMeleeSpeedVelocityScaling).
/// </summary>
public partial class Player
{
    public const string RainbowGunItemId = "RainbowGun";
    public const string VampireKnivesItemId = "VampireKnives";
    public const string ScourgeOfTheCorruptorItemId = "ScourgeoftheCorruptor";

    public const int RainbowGunProjectileId = 250;
    public const int VampireKnifeProjectileId = 304;
    public const int VampireHealOrbProjectileId = 305;
    public const int ScourgeProjectileId = 306;
    public const int ScourgeTinyEaterProjectileId = 307;
    public const int VampireKnivesUseTimeTicks = 16;
    public const int ScourgeUseTimeTicks = 20;
    public const float VampireKnivesShootSpeedPxPerUpdate = 15f;
    public const float ScourgeShootSpeedPxPerUpdate = 14f;
    public const float VampireKnivesLifestealFraction = 0.075f;
    public const int VampireLifestealClassicCap = 80;
    public const int VampireLifestealExpertCap = 70;
    public const float VampireLifestealClassicRegenPerTick = 0.6f;
    public const float VampireLifestealExpertRegenPerTick = 0.5f;
    public const int VampireKnivesBaseCount = 4;
    public const int VampireSpreadRollMin = -35;
    public const int VampireSpreadRollMax = 35;
    public const float VampireSpreadFactor = 0.05f;

    public int RainbowGunsFired { get; private set; }
    public int VampireKnivesThrown { get; private set; }
    public int ScourgeShotsFired { get; private set; }
    public int VampireHealOrbsSpawned { get; private set; }
    public int VampireHealingTotal { get; private set; }
    public float VampireLifeStealForTest => _vampireLifeSteal;
    public float VampireLifeStealCapForTest =>
        IsExpertOrHigherWorld ? VampireLifestealExpertCap : VampireLifestealClassicCap;

    /// <summary>Test override for the random 4..8 Vampire Knives count (&gt;0 forces it).</summary>
    public int VampireKnivesCountOverrideForTest { get; set; } = -1;
    /// <summary>Test override for each ±35 Vampire Knives spread roll; int.MinValue = random.</summary>
    public int VampireKnivesSpreadRollOverrideForTest { get; set; } = int.MinValue;
    /// <summary>Test override propagated to Projectile 306 burst count.</summary>
    public int ScourgeBurstCountOverrideForTest { get; set; } = -1;
    /// <summary>Test override propagated to Projectile 306 burst velocity rolls.</summary>
    public int ScourgeBurstVelocityRollOverrideForTest { get; set; } = int.MinValue;

    private float _vampireLifeSteal = VampireLifestealClassicCap;
    private double _vampireLifeStealTickAccumulator;

    private bool IsExpertOrHigherWorld => _main?.IsExpertOrMaster == true;

    public void ResetBiomeChestWeaponsForTest()
    {
        RainbowGunsFired = 0;
        VampireKnivesThrown = 0;
        ScourgeShotsFired = 0;
        VampireHealOrbsSpawned = 0;
        VampireHealingTotal = 0;
        VampireKnivesCountOverrideForTest = -1;
        VampireKnivesSpreadRollOverrideForTest = int.MinValue;
        ScourgeBurstCountOverrideForTest = -1;
        ScourgeBurstVelocityRollOverrideForTest = int.MinValue;
        _vampireLifeSteal = VampireLifeStealCapForTest;
        _vampireLifeStealTickAccumulator = 0;
    }

    public void SetVampireLifeStealForTest(float value) => _vampireLifeSteal = value;

    public void AdvanceBiomeChestLifeStealForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++)
            StepVampireLifeStealTick();
    }

    internal void TickBiomeChestWeapons(float dt)
    {
        if (dt <= 0f) return;
        _vampireLifeStealTickAccumulator += dt * 60.0;
        int ticks = (int)_vampireLifeStealTickAccumulator;
        if (ticks <= 0) return;
        _vampireLifeStealTickAccumulator -= ticks;
        if (ticks > 8) ticks = 8;
        for (int i = 0; i < ticks; i++)
            StepVampireLifeStealTick();
    }

    private void StepVampireLifeStealTick()
    {
        bool expert = IsExpertOrHigherWorld;
        float cap = expert ? VampireLifestealExpertCap : VampireLifestealClassicCap;
        float regen = expert ? VampireLifestealExpertRegenPerTick : VampireLifestealClassicRegenPerTick;
        if (_vampireLifeSteal < cap)
            _vampireLifeSteal += regen;
        if (_vampireLifeSteal > cap)
            _vampireLifeSteal = cap;
    }

    /// <summary>
    /// Vanilla Projectile.vampireHeal: 7.5% of actual damage is deducted from the
    /// player's lifeSteal pool and delivered by a Projectile 305 orb when the pool is
    /// positive and the integer heal would be at least 1.
    /// </summary>
    internal void OnVampireKnifeHit(int dealtDamage, Vector3 hitPosition)
    {
        if (dealtDamage <= 0 || MoonLeechActive) return;
        float amount = dealtDamage * VampireKnivesLifestealFraction;
        if ((int)amount == 0) return;
        if (_vampireLifeSteal <= 0f) return;
        _vampireLifeSteal -= amount;
        SpawnVampireHealOrb(hitPosition, amount);
    }

    public VampireHealOrb? SpawnVampireHealOrb(Vector3 origin, float healAmountFloat)
    {
        if (_main == null) return null;
        var orb = new VampireHealOrb
        {
            Name = "VampireHealOrb305",
            OwnerPlayer = this,
            SourceItemId = VampireKnivesItemId,
            HealAmountFloat = healAmountFloat,
        };
        _main.AddChild(orb);
        orb.GlobalPosition = origin;
        VampireHealOrbsSpawned++;
        return orb;
    }

    internal int ApplyVampireHeal(int heal)
    {
        if (heal <= 0 || IsDead || MoonLeechActive) return 0;
        int before = Health;
        Health = Math.Min(EffectiveMaxHealth, Health + heal);
        int applied = Math.Max(0, Health - before);
        VampireHealingTotal += applied;
        return applied;
    }

    internal void SpawnRainbowGun(MagicWeaponDefinition def, int baseDamage)
    {
        if (_main == null) return;
        KillExistingRainbowGunFields();
        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 spawnPos = AimOrigin + forward * 0.9f;
        var field = new RainbowGunProjectile
        {
            Name = "RainbowGun250",
            OwnerPlayer = this,
            SourceItemId = RainbowGunItemId,
            Damage = ComputeMagicDamage(baseDamage),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = SelectedMagicKnockback(def.ItemId),
            ArmorPenetration = SelectedItemPrefixArmorPenetration + (int)def.ArmorPenetration,
            InitialDirection = forward,
            InitialSpeedPxPerUpdate = def.ShootSpeedPxPerTick,
            VisualScale = RainbowGunProjectile.ControllerScale,
        };
        _main.AddChild(field);
        field.GlobalPosition = spawnPos;
        // Vanilla Rainbow Gun useAnimation 40 equals its useTime; mirror the
        // prefix-scaled magic cooldown already computed by AttackDispatch.
        _swingDuration = _useCooldown;
        _swingTimer = _swingDuration;
        RainbowGunsFired++;
    }

    private void KillExistingRainbowGunFields()
    {
        if (GetTree() == null) return;
        foreach (Node node in GetTree().GetNodesInGroup("rainbow_gun_projectile"))
        {
            if (node is RainbowGunProjectile field && GodotObject.IsInstanceValid(field) &&
                field.OwnerPlayer == this && !field.Finished)
            {
                field.ForceKill();
            }
        }
    }

    internal bool TryUseVanillaBiomeChestMeleeWeapon(string itemId, int baseDamage,
        int weaponCritBonus)
    {
        if (itemId is not (VampireKnivesItemId or ScourgeOfTheCorruptorItemId)) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return false;
        if (_main == null) return true;
        var type = selected.Type;

        var prefix = ItemPrefix.Get(selected.PrefixId);
        float prefixSpeed = prefix?.SpeedBonus ?? 0f;
        float meleeSpeed = Math.Max(0.25f, MeleeSpeedMultiplier);
        float useTicks = itemId == VampireKnivesItemId
            ? VampireKnivesUseTimeTicks : ScourgeUseTimeTicks;
        float useSeconds = useTicks / 60f /
            Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
        _useCooldown = Math.Max(1f / 60f, useSeconds);
        _swingDuration = _useCooldown;
        _swingTimer = _swingDuration;

        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 right = _camera3D != null ? _camera3D.GlobalBasis.X.Normalized() : Vector3.Right;
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        Vector3 up = _camera3D != null ? _camera3D.GlobalBasis.Y.Normalized() : Vector3.Up;
        if (up.LengthSquared() < 0.001f) up = Vector3.Up;
        Vector3 origin = AimOrigin + forward * 0.9f;

        int damage = ComputeMeleeDamage(baseDamage);
        int critChance = MeleeCritChance + Math.Max(0, weaponCritBonus);
        float defaultKnockback = itemId == VampireKnivesItemId ? 2.75f : 5f;
        float knockback = ApplySelectedPrefixKnockback(type.KnockBack ?? defaultKnockback);
        int armorPenetration = SelectedItemPrefixArmorPenetration;

        if (itemId == VampireKnivesItemId)
        {
            int count = RollVampireKnivesCount();
            float speedPx = VampireKnivesShootSpeedPxPerUpdate / meleeSpeed;
            for (int i = 0; i < count; i++)
            {
                float rollX = NextVampireSpreadRoll();
                float rollY = NextVampireSpreadRoll();
                float spread = VampireSpreadFactor * i;
                Vector3 velocity = forward * speedPx + right * (rollX * spread) +
                    up * (rollY * spread);
                float len = velocity.Length();
                if (len > 0.0001f)
                    velocity = velocity / len * speedPx;
                var knife = new VampireKnifeProjectile
                {
                    Name = "VampireKnife304",
                    OwnerPlayer = this,
                    SourceItemId = itemId,
                    Damage = damage,
                    CritChance = critChance,
                    ApplyDamageVariance = true,
                    Knockback = knockback,
                    ArmorPenetration = armorPenetration,
                    VelocityPxPerUpdate = velocity,
                };
                _main.AddChild(knife);
                knife.GlobalPosition = origin;
            }
            VampireKnivesThrown += count;
            return true;
        }

        float scourgeSpeedPx = ScourgeShootSpeedPxPerUpdate / meleeSpeed;
        var scourge = new ScourgeProjectile
        {
            Name = "ScourgeEater306",
            OwnerPlayer = this,
            SourceItemId = itemId,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            InitialDirection = forward,
            InitialSpeedPxPerUpdate = scourgeSpeedPx,
            BurstCountOverrideForTest = ScourgeBurstCountOverrideForTest,
            BurstVelocityRollOverrideForTest = ScourgeBurstVelocityRollOverrideForTest,
        };
        _main.AddChild(scourge);
        scourge.GlobalPosition = origin;
        ScourgeShotsFired++;
        return true;
    }

    private int RollVampireKnivesCount()
    {
        if (VampireKnivesCountOverrideForTest > 0)
            return VampireKnivesCountOverrideForTest;
        int count = VampireKnivesBaseCount;
        if (GD.RandRange(0, 1) == 0) count++;
        if (GD.RandRange(0, 3) == 0) count++;
        if (GD.RandRange(0, 7) == 0) count++;
        if (GD.RandRange(0, 15) == 0) count++;
        return count;
    }

    private int NextVampireSpreadRoll()
    {
        if (VampireKnivesSpreadRollOverrideForTest != int.MinValue)
        {
            return Math.Clamp(VampireKnivesSpreadRollOverrideForTest,
                VampireSpreadRollMin, VampireSpreadRollMax);
        }
        return GD.RandRange(VampireSpreadRollMin, VampireSpreadRollMax);
    }
}
