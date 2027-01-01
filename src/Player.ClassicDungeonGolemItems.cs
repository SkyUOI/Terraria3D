using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla Terraria 1.4.6.2 classic dungeon / golem / accessory items:
/// - Book of Skulls (Item 1313, Projectile 837): Skeletron expert drop magic book. The
///   item is Weapon-category with mana 18, damage 29, useTime 32, knockback 3.5,
///   autoReuse and noMelee. Spawns a 480-tick piercing homing skull projectile.
/// - Staff of Earth (Item 1296, Projectile 261): Golem drop magic staff with mana 18,
///   damage 125, crit +20, useTime 24, knockback 7.5. Spawns a bouncing boulder with
///   extraUpdates 1, 6 pierce, half damage under 3.5 px/update and an effect-only
///   high-speed ground impact explosion.
/// - Bone Glove (Item 3245, Projectile 532): Skeletron expert accessory. While equipped,
///   every successful use of a damage-dealing item (itemAnimation &gt; 0) whose 60-tick
///   boneGloveTimer is zero throws a bouncing crossbone (damage 25, KB 5, pierce 3,
///   extraUpdates 1, 5-tick local immunity, 25 armor penetration).
/// </summary>
public partial class Player
{
    public const int BoneGloveItemId = 3245;
    public const int BoneGloveCooldownTicks = 60;
    public const int BoneGloveCrossboneDamage = 25;
    public const float BoneGloveCrossboneKnockback = 5f;
    public const int BoneGloveCrossboneArmorPenetration = 25;

    private double _boneGloveTimerTicks;
    public int BoneGloveThrowCount { get; private set; }
    public double BoneGloveTimerTicks => _boneGloveTimerTicks;
    public int BoneGloveCooldownTicksRemaining =>
        Mathf.Max(0, Mathf.CeilToInt((float)_boneGloveTimerTicks));

    public void ResetBoneGloveForTest()
    {
        _boneGloveTimerTicks = 0;
        BoneGloveThrowCount = 0;
    }

    public void AdvanceBoneGloveTimerForTest(int ticks)
    {
        if (ticks <= 0) return;
        _boneGloveTimerTicks = System.Math.Max(0, _boneGloveTimerTicks - ticks);
    }

    private void TickBoneGloveTimer(float dt)
    {
        if (dt <= 0f) return;
        if (_boneGloveTimerTicks > 0)
            _boneGloveTimerTicks = System.Math.Max(0,
                _boneGloveTimerTicks - dt * 60.0);
    }

    /// <summary>
    /// Vanilla Player.ItemCheck boneGlove trigger (Player.cs 36037-36042), invoked from
    /// the item-use success helpers after damage > 0 item use. Uses the 3D camera aim
    /// direction instead of the 2D mouse-world ApplyRangeCompensation helper.
    /// </summary>
    internal void TryTriggerBoneGloveOnItemUse(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId)) return;
        if (ItemRegistry.Get(itemId).Damage <= 0) return;
        if (IsDead || !Equipment.HasAccessory("BoneGlove")) return;
        if (_boneGloveTimerTicks > 0.0001) return;
        if (_main == null) return;
        _boneGloveTimerTicks = BoneGloveCooldownTicks;
        Vector3 center = GlobalPosition + Vector3.Up * 1.1f;
        Vector3 direction = AimDirection;
        var crossbone = new BoneGloveCrossboneProjectile
        {
            Name = "BoneGloveCrossbone532",
            OwnerPlayer = this,
            InitialDirection = direction,
            Damage = BoneGloveCrossboneDamage,
            Knockback = BoneGloveCrossboneKnockback,
            ArmorPenetration = BoneGloveCrossboneArmorPenetration,
            ApplyDamageVariance = false,
            PierceRemaining = BoneGloveCrossboneProjectile.DefaultPierce,
        };
        _main.AddChild(crossbone);
        crossbone.GlobalPosition = center;
        BoneGloveThrowCount++;
    }

    private BookOfSkullsProjectile? SpawnBookOfSkulls(
        MagicWeaponDefinition def, int baseDamage)
    {
        if (_main == null || _camera3D == null) return null;
        Vector3 direction = AimDirection;
        Vector3 spawnPosition = AimOrigin + direction * 0.85f;
        var skull = new BookOfSkullsProjectile
        {
            Name = "BookOfSkulls837",
            OwnerPlayer = this,
            Damage = ComputeMagicDamage(baseDamage),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = SelectedMagicKnockback(def.ItemId),
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            InitialDirection = direction,
            PierceRemaining = def.Pierce,
            TimeLeftTicks = BookOfSkullsProjectile.DefaultTimeLeftTicks,
        };
        _main.AddChild(skull);
        skull.GlobalPosition = spawnPosition;
        return skull;
    }

    private StaffOfEarthBoulderProjectile? SpawnStaffOfEarth(
        MagicWeaponDefinition def, int baseDamage)
    {
        if (_main == null || _camera3D == null) return null;
        Vector3 direction = AimDirection;
        Vector3 spawnPosition = AimOrigin + direction * 0.85f;
        var boulder = new StaffOfEarthBoulderProjectile
        {
            Name = "StaffOfEarthBoulder261",
            OwnerPlayer = this,
            Damage = ComputeMagicDamage(baseDamage),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            Knockback = SelectedMagicKnockback(def.ItemId),
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            InitialDirection = direction,
            PierceRemaining = def.Pierce,
            InitialSpeedPxPerUpdate = def.ShootSpeedPxPerTick,
            TimeLeftUpdates = StaffOfEarthBoulderProjectile.DefaultTimeLeftUpdates,
        };
        _main.AddChild(boulder);
        boulder.GlobalPosition = spawnPosition;
        return boulder;
    }
}
