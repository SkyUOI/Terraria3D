using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Terraria3D.audio;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding.hooks;
using Terraria3D.world;

namespace Terraria3D;

public partial class Player
{
    private void ThrowGelBalloon()
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        var balloon = new MagicProjectile
        {
            Position = _camera3D.GlobalPosition + forward * 0.8f,
            Velocity = forward * 12f + Vector3.Up * 1.6f,
            Damage = 0,
            PierceRemaining = 1,
            GravityScale = 0.35f,
            BoltColor = new Color(1f, 0.54f, 0.9f),
            Kind = DamageType.Ranged,
            OwnerPlayer = this,
            SpriteName = "Projectile_936",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.04f,
            SpriteFps = 8f,
        };
        _main.AddChild(balloon);
        PlayItemUseOrSound("GelBalloon", "Item_1");
    }

    private void ThrowAffectionPotion(string itemId)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        var projectile = CreateAffectionPotionProjectile(itemId,
            _camera3D.GlobalPosition + forward * 0.8f,
            forward * (9f * 0.03125f * 60f));
        _main.AddChild(projectile);
        PlayItemUseOrSound(itemId, "Item_1");
    }

    private MagicProjectile CreateAffectionPotionProjectile(string itemId, Vector3 origin, Vector3 velocity)
    {
        bool love = itemId == "LovePotion";
        return new MagicProjectile
        {
            Name = love ? "LovePotionProjectile" : "StinkPotionProjectile",
            Position = origin,
            Velocity = velocity,
            Damage = 0,
            Kind = DamageType.Ranged,
            PierceRemaining = 1,
            // Vanilla Projectile 370/371 (aiStyle 2): shootSpeed 9 px/tick, no gravity for first 15 ticks,
            // then velocity.Y += 0.3 px/tick^2 and velocity.X *= 0.98 (cap 32 px/tick).
            GravityScale = 0.3f * 3600f / 32f / 9.8f,
            GravityDelaySeconds = 15f / 60f,
            AirDragPerTick = 0.98f,
            MaxFallSpeed = 32f * 0.03125f * 60f,
            LifeSeconds = 60f, // vanilla Projectile.timeLeft = 3600 ticks
            CollisionRadius = 7f * 0.03125f, // 14x14 px hitbox
            SpriteName = love ? "Projectile_370" : "Projectile_371",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.03125f,
            OwnerPlayer = this,
            ShatterStatusBuffId = love ? "Lovestruck" : "Stinky",
            ShatterRadius = 80f * 0.03125f, // vanilla 80 px
            ShatterDuration = 1800f / 60f, // vanilla 1800 ticks = 30 s
            ShatterOnTerrain = true,
        };
    }

    private void ThrowChumBucket()
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        ThrowChumBucketAt(_camera3D.GlobalPosition + forward * 0.8f,
            forward * ChumBucketProjectile.ShootSpeed);
        PlayItemUseOrSound("ChumBucket", "Item_1");
    }

    private ChumBucketProjectile? ThrowChumBucketAt(Vector3 origin, Vector3 velocity)
    {
        if (_main == null) return null;
        var projectile = new ChumBucketProjectile
        {
            Name = "ChumBucketProjectile",
            Velocity = velocity,
            OwnerPlayer = this,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        return projectile;
    }

    /// <summary>Test/showcase helper: spawn a thrown Chum Bucket projectile with explicit origin/velocity.</summary>
    public ChumBucketProjectile? ThrowChumBucketForTest(Vector3 origin, Vector3 velocity) =>
        ThrowChumBucketAt(origin, velocity);

    /// <summary>Test/showcase helper: spawn a thrown Love/Stink potion with explicit origin and velocity.</summary>
    public MagicProjectile? ThrowAffectionPotionForTest(string itemId, Vector3 origin, Vector3 velocity)
    {
        if (_main == null || itemId is not ("LovePotion" or "StinkPotion")) return null;
        var projectile = CreateAffectionPotionProjectile(itemId, origin, velocity);
        _main.AddChild(projectile);
        return projectile;
    }

    public bool ToggleMount()
    {
        if (HasBuff("Stoned")) return false;
        SitUp();
        return SpecialEquip != null && SpecialEquip.ToggleMount();
    }

    public SummonMinion? SpawnPlayerMinion(string staffId, int baseDamage) =>
        SpawnPlayerMinionCore(staffId, baseDamage, true);

    private SummonMinion? SpawnPlayerMinionCore(string staffId, int baseDamage, bool playSound)
    {
        if (_main == null) return null;
        _activeMinions.RemoveAll(m => !GodotObject.IsInstanceValid(m));
        int maxMinions = Math.Max(1, MaxMinionCount);
        if (staffId is "StormTigerStaff" or "AbigailsFlower")
        {
            string stackKind = staffId == "StormTigerStaff" ? "DesertTiger" : "Abigail";
            SummonMinion? existingStacked = null;
            foreach (var existing in _activeMinions)
            {
                if (existing == null || !GodotObject.IsInstanceValid(existing) ||
                    existing.IsQueuedForDeletion() || existing.MinionKind != stackKind)
                    continue;
                existingStacked = existing;
                break;
            }
            if (existingStacked != null)
            {
                // Vanilla Desert Tiger (831) and Abigail (970): every cast adds one
                // hidden gem minion slot while the visible summon stays a single unit.
                if (TotalMinionSlotCost() >= maxMinions)
                {
                    SummonMinion? donor = null;
                    foreach (var m in _activeMinions)
                    {
                        if (m == null || m == existingStacked || !GodotObject.IsInstanceValid(m) ||
                            m.IsQueuedForDeletion()) continue;
                        donor = m;
                        break;
                    }
                    if (donor == null) return existingStacked;
                    _activeMinions.Remove(donor);
                    donor.QueueFree();
                }
                if (staffId == "StormTigerStaff")
                    existingStacked.AddStormTigerStack(baseDamage);
                else
                    existingStacked.AddAbigailStack(baseDamage);
                if (playSound && !TryPlayItemUseSound(staffId))
                    SoundManager.PlayMagic();
                return existingStacked;
            }
        }
        if (staffId == "StardustDragonStaff")
        {
            foreach (var existing in _activeMinions)
            {
                if (existing == null || !GodotObject.IsInstanceValid(existing) ||
                    existing.IsQueuedForDeletion() || existing.MinionKind != "StardustDragon")
                    continue;
                existing.ExtendStardustDragon(baseDamage);
                if (playSound && !TryPlayItemUseSound(staffId))
                    SoundManager.PlayMagic();
                return existing;
            }
        }
        while (TotalMinionSlotCost() + 1 > maxMinions && _activeMinions.Count > 0)
        {
            // Vanilla DespawnMinionsOverCap sorts ascending by minionSlots, so the 0-slot
            // Spazmamini is evicted before any 1-slot minion (then all ties keep oldest).
            if (!TryEvictWeakestMinionForSlot()) break;
        }
        if (staffId == "OpticStaff")
        {
            // Vanilla Player.cs 40302-40311: Optic Staff spawns Projectile 387 Retanimini
            // (minionSlots 1) and Projectile 388 Spazmamini (minionSlots 0) together;
            // the Spazmamini keeps a link to its Retanimini and dies when it is gone.
            int pairId = AllocateTwinPairId();
            int primarySlot = _activeMinions.Count;
            Vector3 spawn = GlobalPosition + new Vector3(0f, 1.0f, 0f);
            var primary = new SummonMinion
            {
                Name = $"Minion_Retanimini_{primarySlot}",
                OwnerPlayer = this,
                MinionKind = "Retanimini",
                BaseDamage = baseDamage,
                SlotIndex = primarySlot,
                MinionSlotCost = 1,
                TwinPairId = pairId,
                Position = spawn + new Vector3(0.8f, 0f, 0f),
            };
            _main.AddChild(primary);
            _activeMinions.Add(primary);
            int secondarySlot = _activeMinions.Count;
            var secondary = new SummonMinion
            {
                Name = $"Minion_Spazmamini_{secondarySlot}",
                OwnerPlayer = this,
                MinionKind = "Spazmamini",
                BaseDamage = baseDamage,
                SlotIndex = secondarySlot,
                MinionSlotCost = 0,
                TwinPairId = pairId,
                Position = spawn - new Vector3(0.8f, 0f, 0f),
            };
            _main.AddChild(secondary);
            _activeMinions.Add(secondary);
            ClassicSummonPairSpawnsForTest++;
            if (playSound && !TryPlayItemUseSound(staffId))
                SoundManager.PlayMagic();
            return primary;
        }
        string kind = staffId switch
        {
            "ImpStaff" => "Imp",
            "HornetStaff" => "Hornet",
            "PygmyStaff" => "Pygmy",
            "TempestStaff" => "Sharknado",
            "EmpressBlade" => "Terraprisma",
            "Smolstar" => "EnchantedDagger",
            "RavenStaff" => "Raven",
            "PirateStaff" => "Pirate",
            "XenoStaff" => "Xeno",
            "SpiderStaff" => "Spider",
            "FlinxStaff" => "Flinx",
            "DeadlySphereStaff" => "DeadlySphere",
            "StardustCellStaff" => "StardustCell",
            "StardustDragonStaff" => "StardustDragon",
            "BabyBirdStaff" => "Finch",
            "VampireFrogStaff" => "VampireFrog",
            "StormTigerStaff" => "DesertTiger",
            "AbigailsFlower" => "Abigail",
            "SanguineStaff" => "SanguineBat",
            "DeadCellsMushroomBoiSummonItem" => "MushroomBoi",
            "ClayPotMinion" => "ClayPot",
            "ForbiddenMinion" => "ForbiddenMinion",
            _ => "BabySlime",
        };
        int spriteVariant = staffId == "SpiderStaff" ? NextSpiderMinionVariant() : 0;
        Vector3 minionSpawnPos = staffId == "ForbiddenMinion"
            ? ResolveCursorMinionSpawnPosition()
            : GlobalPosition + new Vector3(1.2f, 1.0f, 0f);
        var minion = new SummonMinion
        {
            Name = $"Minion_{kind}_{_activeMinions.Count}",
            OwnerPlayer = this,
            MinionKind = kind,
            SpriteVariant = spriteVariant,
            BaseDamage = baseDamage,
            SlotIndex = _activeMinions.Count,
            Position = minionSpawnPos,
            ForbiddenInitialAi0 = staffId == "ForbiddenMinion" ? 45 : 0,
        };
        _main.AddChild(minion);
        _activeMinions.Add(minion);
        if (staffId == "SanguineStaff")
            SyncSanguineStaffBuff();
        if (staffId == "DeadCellsMushroomBoiSummonItem")
        {
            DeadCellsMushroomStaffCastsForTest++;
            SyncDeadCellsMinionBuffs();
        }
        else if (staffId == "ClayPotMinion")
        {
            ClayBudStaffCastsForTest++;
            SyncDeadCellsMinionBuffs();
        }
        else if (staffId == "ForbiddenMinion")
        {
            ForbiddenRuinStaffCastsForTest++;
            SyncForbiddenMinionBuff();
        }
        if (playSound && !TryPlayItemUseSound(staffId))
            SoundManager.PlayMagic();
        return minion;
    }

    private int TotalMinionSlotCost()
    {
        int total = 0;
        for (int i = 0; i < _activeMinions.Count; i++)
        {
            SummonMinion? minion = _activeMinions[i];
            if (minion == null || !GodotObject.IsInstanceValid(minion) || minion.IsQueuedForDeletion())
                continue;
            total += Math.Max(0, minion.MinionSlotCost);
        }
        return total;
    }

    /// <summary>Classic Terraria Goblin Tinkerer Reforge: spends 50 copper and rolls a new prefix on the selected item.</summary>
    public int ReforgeSelectedItem(bool requireCoins = true) =>
        ReforgeStack(Inventory.SelectedItem, requireCoins);

    /// <summary>Reforge an arbitrary weapon/tool/accessory stack (used by the Goblin Tinkerer UI).</summary>
    public int ReforgeStack(ItemStack? stack, bool requireCoins = true)
    {
        if (stack == null || stack.IsEmpty || stack.Type == null) return 0;
        var type = stack.Type;
        if (!ItemPrefix.CanReforge(type)) return 0;
        var cat = type.Category;
        if (requireCoins && !Inventory.SpendCopperValue(ItemPrefix.ReforgeCostCopper)) return 0;

        int next = ItemPrefix.RollDifferent(cat, stack.PrefixId, type, stack.ItemId);
        stack.PrefixId = next;
        SoundManager.PlayCoins();
        return next;
    }

    public int GetSelectedPrefixId() => Inventory.SelectedItem?.PrefixId ?? 0;

    public int GetInventoryItemPrefix(string itemId)
    {
        foreach (var stack in Inventory.Main)
            if (!stack.IsEmpty && stack.ItemId == itemId) return stack.PrefixId;
        return 0;
    }

    public void SetHeldCursorForTest(string? itemId, int amount = 1, int prefixId = 0) =>
        Inventory.Held = string.IsNullOrEmpty(itemId) || amount <= 0
            ? ItemStack.Empty
            : new ItemStack(itemId, amount, prefixId);

    public string HeldCursorItemIdForTest => Inventory.Held.ItemId ?? string.Empty;
    public int HeldCursorAmountForTest => Inventory.Held.IsEmpty ? 0 : Inventory.Held.Amount;
    public int HeldCursorPrefixForTest => Inventory.Held.IsEmpty ? 0 : Inventory.Held.PrefixId;

    public string MainSlotItemForTest(int slot) =>
        slot >= 0 && slot < Inventory.MainSlots ? Inventory.Main[slot].ItemId ?? string.Empty : string.Empty;

    public int MainSlotPrefixForTest(int slot) =>
        slot >= 0 && slot < Inventory.MainSlots && !Inventory.Main[slot].IsEmpty ? Inventory.Main[slot].PrefixId : -1;

    public bool MainSlotFavoriteForTest(int slot) =>
        slot >= 0 && slot < Inventory.MainSlots && !Inventory.Main[slot].IsEmpty && Inventory.Main[slot].IsFavorite;

    public void SetMainSlotFavoriteForTest(int slot, bool favorite)
    {
        if (slot >= 0 && slot < Inventory.MainSlots && !Inventory.Main[slot].IsEmpty)
            Inventory.Main[slot].IsFavorite = favorite;
    }

    public void GiveFavoriteItemForTest(string itemId, int amount, int prefixId)
    {
        Inventory.AddItem(itemId, amount, prefixId, isFavorite: true);
    }

    public string EquippedArmorItemForTest(int row, bool vanity = false)
    {
        var stack = vanity
            ? (row >= 0 && row < Equipment.VanityArmor.Length ? Equipment.VanityArmor[row] : ItemStack.Empty)
            : (row == 0 ? Equipment.HeadArmor : row == 1 ? Equipment.BodyArmor : row == 2 ? Equipment.LegsArmor : ItemStack.Empty);
        return stack.IsEmpty ? string.Empty : stack.ItemId ?? string.Empty;
    }

    public int EquippedArmorPrefixForTest(int row, bool vanity = false)
    {
        var stack = vanity
            ? (row >= 0 && row < Equipment.VanityArmor.Length ? Equipment.VanityArmor[row] : ItemStack.Empty)
            : (row == 0 ? Equipment.HeadArmor : row == 1 ? Equipment.BodyArmor : row == 2 ? Equipment.LegsArmor : ItemStack.Empty);
        return stack.IsEmpty ? -1 : stack.PrefixId;
    }

    public string EquippedAccessoryItemForTest(int slot, bool vanity = false)
    {
        var array = vanity ? Equipment.VanityAccessories : Equipment.Accessories;
        return slot >= 0 && slot < array.Length && !array[slot].IsEmpty
            ? array[slot].ItemId ?? string.Empty : string.Empty;
    }

    public int EquippedAccessoryPrefixForTest(int slot, bool vanity = false)
    {
        var array = vanity ? Equipment.VanityAccessories : Equipment.Accessories;
        return slot >= 0 && slot < array.Length && !array[slot].IsEmpty
            ? array[slot].PrefixId : -1;
    }

    public bool EquipAccessoryWithPrefix(string accessoryId, int prefixId)
    {
        if (!EquipAccessory(accessoryId)) return false;
        for (int i = 0; i < Equipment.Accessories.Length; i++)
        {
            if (Equipment.Accessories[i].ItemId == accessoryId)
            {
                Equipment.Accessories[i].PrefixId = prefixId;
                break;
            }
        }
        return true;
    }

    public bool IsLightPetVisible() => SpecialEquip?.GetNodeOrNull<Node3D>("ShadowOrbPet")?.Visible == true;
    public bool IsTentacleLightPetVisible() => SpecialEquip?.TentacleLightPetVisible == true;
    public bool HasRainbowCursorEffect => Equipment.HasRainbowCursor;
    public bool HasDivingHelmetEffect => Equipment.HasDivingHelmetEffect;

    private float QuiverVelocityMultiplier => Equipment.HasMagicQuiver ? 1.1f : 1f;
    private float QuiverKnockbackMultiplier => Equipment.HasMagicQuiver ? 1.1f : 1f;
    private int ArrowAmmoFlatDamageBonus =>
        (Equipment.HasMoltenQuiver ? 2 : 0) + (Equipment.HasSharpBarb ? 1 : 0);

    private bool ConsumeArrow()
    {
        float saveChance = Equipment.GetAmmoSaveChanceForAmmo("arrow");
        bool saved = saveChance > 0f && GD.Randf() < saveChance;
        for (int i = 0; i < Inventory.Ammo.Length; i++)
        {
            var stack = Inventory.Ammo[i];
            if (!stack.IsEmpty && stack.ItemId == "WoodenArrow")
            {
                if (!saved)
                {
                    stack.Amount--;
                    if (stack.Amount <= 0) Inventory.Ammo[i] = ItemStack.Empty;
                }
                return true;
            }
        }
        if (Inventory.CountItem("WoodenArrow") <= 0) return false;
        if (saved) return true;
        return Inventory.ConsumeItem("WoodenArrow", 1);
    }

    private bool TryConsumeAmmo(string ammoKind, float weaponSaveChance, out int ammoDamage)
    {
        ammoDamage = 0;
        string? ammoId = ammoKind switch
        {
            "bullet" => "MusketBall",
            "rocket" => "RocketI",
            "candyCorn" => "CandyCorn",
            "jackOLantern" => "ExplosiveJackOLantern",
            "stake" => "Stake",
            "gel" => "Gel",
            _ => null,
        };
        if (ammoId == null) return false;
        // Independent vanilla no-consume rolls: armor/accessory (plus quiver for
        // Arrow/Stake only) ammo save + weapon-specific chance.
        float equipmentSave = Equipment.GetAmmoSaveChanceForAmmo(ammoKind);
        float saveChance = 1f - (1f - Mathf.Clamp(equipmentSave, 0f, 1f)) *
            (1f - Mathf.Clamp(weaponSaveChance, 0f, 1f));
        bool saved = saveChance > 0f && GD.Randf() < saveChance;
        for (int i = 0; i < Inventory.Ammo.Length; i++)
        {
            var stack = Inventory.Ammo[i];
            if (stack.IsEmpty || stack.ItemId != ammoId) continue;
            ammoDamage = ItemRegistry.Get(ammoId).Damage;
            if (!saved)
            {
                stack.Amount--;
                if (stack.Amount <= 0) Inventory.Ammo[i] = ItemStack.Empty;
            }
            return true;
        }
        if (Inventory.CountItem(ammoId) <= 0) return false;
        ammoDamage = ItemRegistry.Get(ammoId).Damage;
        if (!saved)
            Inventory.ConsumeItem(ammoId, 1);
        return true;
    }

    private bool TryFireGun(string itemId, int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        (string ammoKind, float weaponSaveChance, float speed, string sprite, int frames,
            float pixel, float fps, float explosionRadius, Color color, int critBonus, float knockback, float life) = itemId switch
            {
                "SDMG" => ("bullet", 2f / 3f, 34f, "", 1, 0.03f, 12f, 0f,
                    new Color(1.0f, 0.86f, 0.35f), 10, 2.5f, 2.0f),
                "Celeb2" => ("rocket", 0.5f, 22f, "Projectile_714", 7, 0.03f, 14f, 2.8f,
                    new Color(1.0f, 0.58f, 0.22f), 0, 6.0f, 4.0f),
                // Vanilla Pew-matic Horn: useAmmo Bullet, shoot 968, shootSpeed 14, knockBack 1.
                "PewMaticHorn" => ("bullet", 0f, 26.25f, "Projectile_968", 24, 0.03125f, 30f, 0f,
                    new Color(0.95f, 0.86f, 0.55f), 0, 1.0f, 1.6f),
                _ => ("", 0f, 0f, "", 1, 0.03f, 8f, 0f, Colors.White, 0, 3.5f, 2.0f),
            };
        if (ammoKind.Length == 0) return false;
        if (!TryConsumeAmmo(ammoKind, weaponSaveChance, out int ammoDamage)) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (itemId == "SDMG")
        {
            // Vanilla SDMG ±40/2000 = ±0.02 rad horizontal/vertical inaccuracy.
            forward = forward.Rotated(Vector3.Up, (GD.Randf() - 0.5f) * 0.02f);
        }
        var projectile = new GunProjectile
        {
            Name = itemId switch
            {
                "SDMG" => "SDMGBullet",
                "PewMaticHorn" => "PewMaticHornShot",
                _ => "CelebrationRocket",
            },
            Position = _camera3D.GlobalPosition + forward * 0.9f,
            Velocity = forward * speed,
            Damage = ComputeRangedDamage(baseDamage + ammoDamage),
            CritChance = RangedCritChance + critBonus + SelectedItemPrefixCritBonus,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            OwnerPlayer = this,
            Kind = DamageType.Ranged,
            Knockback = ApplySelectedPrefixKnockback(knockback),
            BoltColor = color,
            ExplosionRadius = explosionRadius,
            SpriteName = sprite,
            SpriteFrames = frames,
            SpritePixelWorldSize = pixel,
            SpriteFps = fps,
            LifeSeconds = life,
        };
        _main.AddChild(projectile);
        return true;
    }

    public TerrarianYoyo? ActiveYoyo { get; private set; }
    private void FireTerrarianYoyo(int baseDamage, string itemId = "Terrarian")
    {
        if (_camera3D == null || _main == null) return;
        if (ActiveYoyo != null && GodotObject.IsInstanceValid(ActiveYoyo) && !ActiveYoyo.IsReturning)
            return;
        Vector3 forward = -_camera3D.GlobalBasis.Z;
        forward.Y = 0f;
        if (forward.LengthSquared() > 0.001f)
            forward = forward.Normalized();
        else
            forward = -GlobalBasis.Z;
        bool flairon = itemId is "Flairon" or "FlaironFlail";
        string sprite = itemId switch
        {
            "Kraken" => "Projectile_554",
            "Flairon" => "Projectile_404",
            "FlaironFlail" => "Projectile_1058",
            "RedsYoyo" => "Projectile_550",
            "ValkyrieYoyo" => "Projectile_551",
            _ => "Projectile_603",
        };
        float pixel = itemId switch
        {
            "Kraken" => 0.06f,
            _ => 0.045f,
        };
        int damage = ComputeMeleeDamage(baseDamage);
        int critChance = SelectedItemCriticalBonus + MeleeCritChance;
        var yoyo = new TerrarianYoyo
        {
            Name = itemId switch
            {
                "Kraken" => "KrakenYoyo",
                "Flairon" => "FlaironProjectile",
                "FlaironFlail" => "FlaironFlailProjectile",
                "RedsYoyo" => "RedsYoyoProjectile",
                "ValkyrieYoyo" => "ValkyrieYoyoProjectile",
                _ => "TerrarianYoyo",
            },
            OwnerPlayer = this,
            Direction = forward,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(itemId switch
            {
                "Terrarian" => 6.5f,
                "Flairon" or "FlaironFlail" => 4.5f,
                _ => 2.5f,
            }),
            SpriteName = sprite,
            SpriteFrames = 1,
            PixelWorldSize = pixel,
            OutRange = flairon ? 7.0f : 8.0f,
            OutSpeed = flairon ? 15.0f : 17.0f,
            ReturnSpeed = flairon ? 20.0f : 24.0f,
            LightColor = itemId switch
            {
                "Kraken" => new Color(0.72f, 0.45f, 1.0f),
                "RedsYoyo" => new Color(1.0f, 0.32f, 0.32f),
                "ValkyrieYoyo" => new Color(1.0f, 0.86f, 0.35f),
                _ => new Color(0.35f, 1.0f, 0.55f),
            },
            SourceItemId = itemId,
            IsFlail = flairon,
            HoverWhileHeld = !flairon,
            LocalHitCooldownSeconds = flairon ? 10f / 60f : 0.25f,
            SpawnBubblesOnHit = flairon,
        };
        ActiveYoyo = yoyo;
        _main.AddChild(yoyo);
    }

    private void FireFlyingDragon(int baseDamage, int critBonus = 0)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        var projectile = new MagicProjectile
        {
            Name = "FlyingDragonShot",
            Position = _camera3D.GlobalPosition + forward * 0.9f,
            Velocity = forward * 31.875f,
            Damage = ComputeMeleeDamage(baseDamage),
            CritChance = critBonus + MeleeCritChance,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(4f),
            PierceRemaining = 5,
            BoltColor = new Color(0.95f, 0.95f, 1.0f),
            Kind = DamageType.Melee,
            OwnerPlayer = this,
            SpriteName = "Projectile_684",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.03125f,
            SpriteFps = 8f,
            LifeSeconds = 1.6f,
            CollisionRadius = 0.95f,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = projectile.Position;
    }

    private bool TryFireAerialBane(int bowDamage, int critBonus)
    {
        if (_camera3D == null || _main == null) return false;
        if (!ConsumeArrow()) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        int damage = ComputeArrowDamageFromParts(bowDamage, 5 + ArrowAmmoFlatDamageBonus);
        // 38 + 5 (Wooden Arrow) = 43; vanilla 3859 fires 6 Projectile 710 arrows.
        float[] angles = [-0.14f, -0.084f, -0.028f, 0.028f, 0.084f, 0.14f];
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 dir = forward.Rotated(Vector3.Up, angles[i]).Normalized();
            var arrow = new MagicProjectile
            {
                Name = "AerialBaneArrow",
                Position = _camera3D.GlobalPosition + dir * 0.85f,
                Velocity = dir * 16.5f * ArrowSpeedMultiplier * QuiverVelocityMultiplier,
                Damage = damage,
                CritChance = RangedCritChance + critBonus,
                ApplyDamageVariance = true,
                ArmorPenetration = SelectedItemPrefixArmorPenetration,
                Knockback = ApplySelectedPrefixKnockback(4.5f) * QuiverKnockbackMultiplier,
                PierceRemaining = 1,
                GravityScale = 1.4f,
                BoltColor = new Color(1.0f, 0.78f, 0.45f),
                Kind = DamageType.Ranged,
                OwnerPlayer = this,
                TriggersPhantasmEcho = true,
                SpriteName = "Projectile_710",
                SpriteFrames = 1,
                SpritePixelWorldSize = 0.03125f,
                SpriteFps = 8f,
                LifeSeconds = 5.0f,
                CollisionRadius = 0.5f,
                AirborneDamageMultiplier = 1.5f,
                SplitOnHitCount = 5,
                SplitDamage = damage,
                SplitSpreadRadians = Mathf.Pi / 2f,
                SplitSpeed = 11.25f * ArrowSpeedMultiplier,
                SplitSpriteName = "Projectile_710",
                SplitSpriteFrames = 1,
                SplitPixelWorldSize = 0.03125f,
                SplitGravityScale = 1.4f,
                SplitLifeSeconds = 4.0f,
            };
            _main.AddChild(arrow);
            arrow.GlobalPosition = arrow.Position;
        }
        return true;
    }

    private void FireSkyDragonsFury(int baseDamage, int critBonus = 0)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        var projectile = new MagicProjectile
        {
            Name = "SkyDragonsFury",
            Position = _camera3D.GlobalPosition + forward * 0.9f,
            Velocity = forward * 26.25f,
            Damage = ComputeMeleeDamage(baseDamage),
            CritChance = critBonus + MeleeCritChance,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(5f),
            PierceRemaining = 8,
            BoltColor = new Color(0.75f, 0.85f, 1.0f),
            Kind = DamageType.Melee,
            OwnerPlayer = this,
            SpriteName = "Projectile_707",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.02f,
            SpriteFps = 12f,
            LifeSeconds = 0.45f,
            CollisionRadius = 0.85f,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = projectile.Position;
    }

    /// <summary>Sleepy Octopod (3835) special: immediate spin hit + delayed 3x Projectile 698 ground smash (+25 crit).</summary>
    private void FireSleepyOctopod(int baseDamage, int weaponCritBonus)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 center = _camera3D.GlobalPosition + forward * 1.9f;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            var query = new PhysicsShapeQueryParameters3D
            {
                Shape = new SphereShape3D { Radius = 1.25f },
                Transform = new Transform3D(Basis.Identity, center),
                CollisionMask = 1,
            };
            foreach (var hit in space.IntersectShape(query))
            {
                var collider = hit["collider"].As<Node>();
                if (collider is entities.npcs.Npc || collider is not IDamageable target || target == this || target.IsDead)
                    continue;
                Vector3 kb = (target.GlobalPosition - GlobalPosition);
                kb.Y = 0f;
                kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : forward;
                target.TakeDamage(ComputeMeleeDamage(baseDamage), kb, ApplySelectedPrefixKnockback(7f), DamageType.Melee,
                    RollCritical(weaponCritBonus + MeleeCritChance), rollDamageVariance: true,
                    armorPenetration: SelectedItemPrefixArmorPenetration);
                break;
            }
        }
        Vector3 targetPoint;
        var terrainHit = RaycastTerrain(9f);
        if (terrainHit != null && _main.Terrain != null)
            targetPoint = _main.Terrain.ToGlobal((Vector3)terrainHit.Position + new Vector3(0.5f, 1.0f, 0.5f));
        else
        {
            Vector3 flat = forward; flat.Y = 0f;
            if (flat.LengthSquared() < 0.001f) flat = Vector3.Forward;
            flat = flat.Normalized();
            targetPoint = GlobalPosition + flat * 3.0f;
            targetPoint.Y = GlobalPosition.Y - 0.9f;
        }
        var shockwave = new Dd2Shockwave
        {
            Name = "SleepyOctopodSmash",
            OwnerPlayer = this,
            Damage = ComputeMeleeDamage(baseDamage * 3),
            CritChance = weaponCritBonus + MeleeCritChance + 25,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(6.5f),
            // Vanilla Projectile 698 hitbox width 75 px -> 2.34375 m explosion radius.
            Radius = 2.34375f,
            Delay = 0.4f,
        };
        _main.AddChild(shockwave);
        shockwave.GlobalPosition = targetPoint;
    }

    /// <summary>
    /// Phantom Phoenix (3854), vanilla Projectile 705/706: each shot consumes one arrow and
    /// fires two arrows; every third shot instead fires a 2x damage phoenix (Projectile 706,
    /// 120-tick lifetime, 10-tick local hit cooldown, infinite pierce).
    /// </summary>
    private bool TryFirePhantomPhoenix(int bowDamage, int critBonus)
    {
        if (_camera3D == null || _main == null) return false;
        if (!ConsumeArrow()) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        _phoenixShotCounter++;
        if (_phoenixShotCounter >= 3)
        {
            _phoenixShotCounter = 0;
            var phoenix = new MagicProjectile
            {
                Name = "PhantomPhoenixBird",
                OwnerPlayer = this,
                Position = _camera3D.GlobalPosition + forward * 0.9f,
                Velocity = forward * 30f * ArrowSpeedMultiplier,
                Damage = ComputeArrowDamageFromParts(bowDamage * 2,
                    (5 + ArrowAmmoFlatDamageBonus) * 2),
                CritChance = RangedCritChance + critBonus,
                ApplyDamageVariance = true,
                ArmorPenetration = SelectedItemPrefixArmorPenetration,
                Knockback = ApplySelectedPrefixKnockback(2f) * QuiverKnockbackMultiplier,
                PierceRemaining = 999,
                RepeatHitCooldownSeconds = 10f / 60f,
                BoltColor = new Color(1f, 0.55f, 0.18f),
                Kind = DamageType.Ranged,
                SpriteName = "Projectile_706",
                SpriteFrames = 8,
                SpritePixelWorldSize = 0.03125f,
                SpriteFps = 12f,
                LifeSeconds = 2.0f,
                CollisionRadius = 0.95f,
            };
            _main.AddChild(phoenix);
            phoenix.GlobalPosition = phoenix.Position;
        }
        else
        {
            int damage = ComputeArrowDamageFromParts(bowDamage, 5 + ArrowAmmoFlatDamageBonus);
            foreach (float spread in new[] { -0.025f, 0.025f })
            {
                Vector3 dir = forward.Rotated(Vector3.Up, spread);
                var arrow = new ArrowProjectile
                {
                    Position = _camera3D.GlobalPosition + forward * 0.8f,
                    Velocity = dir * 22.5f * ArrowSpeedMultiplier * QuiverVelocityMultiplier, // vanilla 12 px/tick
                    Damage = damage,
                    CritChance = RangedCritChance + critBonus,
                    ApplyDamageVariance = true,
                    ArmorPenetration = SelectedItemPrefixArmorPenetration,
                    Knockback = ApplySelectedPrefixKnockback(2f) * QuiverKnockbackMultiplier,
                    OwnerPlayer = this,
                };
                _main.AddChild(arrow);
            }
        }
        return true;
    }

    /// <summary>Right-click alternate weapon actions (currently Tome of Infinite Wisdom's 704 tornado).</summary>
    /// <summary>Vanilla HasItemSwap pair 2611 Flairon (Flairoon) &lt;-&gt; 5526 FlaironFlail.</summary>
    public static string? ToggledFlaironForm(string? itemId) => itemId switch
    {
        "Flairon" => "FlaironFlail",
        "FlaironFlail" => "Flairon",
        _ => null,
    };

    public static bool TryToggleFlaironForm(ItemStack? stack)
    {
        if (stack == null || stack.IsEmpty) return false;
        string? next = ToggledFlaironForm(stack.ItemId);
        if (next == null) return false;
        stack.ItemId = next;
        return true;
    }

    public bool UseAlternateItem()
    {
        if (TryToggleVoidBagSelected()) return true;
        if (ToggleEncumberingStoneSelected()) return true;
        if (TryToggleGuideBookSelected()) return true;
        if (Inventory.SelectedItem?.ItemId is "Shellphone" or "ShellphoneSpawn" or "ShellphoneOcean" or
            "ShellphoneHell" or "ShellphoneDummy")
            return TryCycleShellphoneSelected();
        if (TryToggleFlaironForm(Inventory.SelectedItem))
        {
            SoundManager.PlayLegacyNamedCue("Menu_Tick");
            return true;
        }
        if (Inventory.SelectedItem?.ItemId != "BookStaff" || _main == null || _camera3D == null) return false;
        if (_useCooldown <= 0f)
            TryFireTomeTornado();
        return true;
    }

    /// <summary>
    /// Tome of Infinite Wisdom alternate fire (vanilla Projectile 704): 1.75x damage stationary
    /// tornado cloud lasting several seconds and hitting enemies repeatedly.
    /// </summary>
    public bool TryFireTomeTornado()
    {
        if (Inventory.SelectedItem?.ItemId != "BookStaff" || _main == null || _camera3D == null) return false;
        var type = Inventory.SelectedItem.Type;
        if (type == null) return false;
        // Vanilla ItemCheck_PayMana_GetManaCostToPay doubles Tome of Infinite Wisdom's 20 mana on alt fire.
        int manaCost = ApplySelectedItemManaCost(40);
        if (Mana < manaCost) return false;
        Mana -= manaCost;
        int baseDamage = ComputeSelectedWeaponBaseDamage(type);
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 flat = forward; flat.Y = 0f;
        if (flat.LengthSquared() < 0.001f) flat = Vector3.Forward;
        flat = flat.Normalized();
        Vector3 spawnPoint = GlobalPosition + flat * 0.7f;
        spawnPoint.Y += 0.02f;
        var tornado = new Dd2Tornado
        {
            Name = "TomeOfInfiniteWisdomTornado",
            OwnerPlayer = this,
            Direction = flat,
            Damage = ComputeMagicDamage(baseMathDamage(baseDamage)),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = SelectedMagicKnockback("BookStaff"),
            Kind = DamageType.Magic,
            LifeSeconds = 5f,
            Speed = 5.5f, // vanilla Projectile 704 moves at 11 px/tick
            RepeatHitCooldownSeconds = 0.5f,
        };
        _main.AddChild(tornado);
        tornado.GlobalPosition = spawnPoint;
        _useCooldown = Mathf.Max(_useCooldown, 0.35f);
        return true;
    }

    private static int baseMathDamage(int baseDamage) => Mathf.Max(1, Mathf.RoundToInt(baseDamage * 1.75f));

    private void FireLunarFlares(int baseDamage)
    {
        if (_camera3D == null || _main == null) return;
        var hit = RaycastTerrain(30f);
        Vector3 target;
        if (hit != null)
        {
            target = _main.Terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f + Vector3.Up * 0.25f);
        }
        else
        {
            Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
            target = _camera3D.GlobalPosition + forward * 12f;
        }
        for (int i = 0; i < 3; i++)
        {
            Vector3 spread = new((GD.Randf() - 0.5f) * 3.0f, 0f, (GD.Randf() - 0.5f) * 3.0f);
            Vector3 targetPos = target + spread;
            Vector3 start = targetPos + Vector3.Up * (10f + i * 1.1f);
            var flare = new LunarFlareProjectile
            {
                Name = "LunarFlare",
                OwnerPlayer = this,
                StartPosition = start,
                TargetPosition = targetPos,
                Damage = ComputeMagicDamage(baseDamage),
                CritChance = MagicCritChance + SelectedItemCriticalBonus,
                ApplyDamageVariance = true,
                ArmorPenetration = SelectedItemPrefixArmorPenetration,
                Knockback = SelectedMagicKnockback("LunarFlareBook"),
            };
            _main.AddChild(flare);
        }
    }

    private bool TryCastMagicWeapon(string itemId, int baseDamage)
    {
        if (TryCastMissingMagicWeapon(itemId, baseDamage))
            return true;
        if (itemId is "BeeGun" or "WaspGun")
            return TryCastBeeGun(itemId, baseDamage);
        if (itemId is "BatScepter" or "Razorpine" or "BlizzardStaff")
            return TryCastMoonEventMagic(itemId, baseDamage);
        var spec = MagicWeaponSpec(itemId);
        if (spec.BaseCost < 0) return false;
        int manaCost = ApplySelectedItemManaCost(spec.BaseCost);
        if (_camera3D == null || _main == null || Mana < manaCost) return false;

        Mana -= manaCost;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        (string spriteName, int spriteFrames, float pixel, float fps) = itemId switch
        {
            // Authentic vanilla projectile sprites (vertical frame strips).
            "MagicMissile" => ("Projectile_16", 1, 0.035f, 8f),
            "RainbowRod" => ("Projectile_79", 1, 0.035f, 8f),
            "Flamelash" => ("Projectile_34", 8, 0.032f, 12f),
            "SpiritFlame" => ("Projectile_659", 6, 0.035f, 10f),
            "MeteorStaff" => ("Projectile_424", 1, 0.035f, 8f),
            "NebulaArcanum" => ("Projectile_617", 1, 0.035f, 8f),
            "NebulaBlaze" => ("Projectile_634", 4, 0.035f, 12f),
            "BubbleGun" => ("Projectile_410", 1, 0.055f, 12f),
            "RazorbladeTyphoon" => ("Projectile_409", 3, 0.04f, 14f),
            "FairyQueenMagicItem" => ("Projectile_931", 1, 0.045f, 8f),
            "SparkleGuitar" => ("Projectile_856", 1, 0.045f, 8f),
            "WeatherPain" => ("Projectile_969", 8, 0.03125f, 12f),
            "ApprenticeStaffT3" => ("Projectile_711", 1, 0.025f, 8f),
            "BookStaff" => ("Projectile_712", 8, 0.025f, 12f),
            _ => ("", 1, 0.03f, 8f),
        };
        float magicKnockback = SelectedMagicKnockback(itemId);
        if (itemId == "ApprenticeStaffT3")
        {
            // Vanilla item 3870 spawns three Projectile 711 shots in a small fan.
            int apprenticeDamage = ComputeMagicDamage(baseDamage);
            for (int i = 0; i < 3; i++)
            {
                Vector3 dir = forward.Rotated(Vector3.Up, (i - 1) * 0.10f);
                var shot = new MagicProjectile
                {
                    Name = "BetsysWrathShot",
                    Position = _camera3D.GlobalPosition + forward * 1.3f,
                    Velocity = dir * spec.Speed,
                    Damage = apprenticeDamage,
                    CritChance = MagicCritChance + SelectedItemCriticalBonus,
                    ApplyDamageVariance = true,
                    ArmorPenetration = SelectedItemPrefixArmorPenetration,
                    Knockback = magicKnockback,
                    PierceRemaining = spec.Pierce,
                    BoltColor = spec.Color,
                    Kind = DamageType.Magic,
                    OwnerPlayer = this,
                    SpriteName = spriteName,
                    SpriteFrames = spriteFrames,
                    SpritePixelWorldSize = pixel,
                    SpriteFps = fps,
                    LifeSeconds = 2.5f,
                    CollisionRadius = 0.7f,
                };
                _main.AddChild(shot);
                shot.GlobalPosition = shot.Position;
            }
            return true;
        }
        var bolt = new MagicProjectile
        {
            Position = _camera3D.GlobalPosition + forward * 0.85f,
            Velocity = forward * spec.Speed,
            Damage = ComputeMagicDamage(baseDamage),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = magicKnockback,
            PierceRemaining = spec.Pierce,
            BoltColor = spec.Color,
            Kind = DamageType.Magic,
            OwnerPlayer = this,
            SpriteName = spriteName,
            SpriteFrames = spriteFrames,
            SpritePixelWorldSize = pixel,
            SpriteFps = fps,
        };
        bolt.SourceItemId = itemId;
        if (itemId is "MagicMissile" or "RainbowRod" or "Flamelash")
        {
            // Vanilla channeled guided staves: projectiles steer toward the cursor aim;
            // Magic Missile/Flame Lash use 6 px/tick speed with strong steering.
            bolt.GuidedByOwner = true;
            bolt.GuidedSpeed = spec.Speed;
            bolt.GuidedTurnRate = itemId == "RainbowRod" ? 0.22f : 0.30f;
            bolt.LifeSeconds = 2.0f;
            bolt.CollisionRadius = 0.45f;
        }
        else if (itemId == "SpiritFlame")
        {
            // Spirit Flame (Projectile 659): slow homing spirit flame, 120-tick lifetime.
            bolt.HomingRange = 20f;
            bolt.HomingSpeed = 16f;
            bolt.HomingTurn = 0.14f;
            bolt.LifeSeconds = 2.5f;
            bolt.CollisionRadius = 0.55f;
        }
        else if (itemId == "NebulaArcanum")
        {
            // Nebula Arcanum (Projectile 617): slow piercing orb with local repeat-hit immunity.
            bolt.UsesLocalNPCImmunity = true;
            bolt.LocalHitCooldownSeconds = 0.25f;
            bolt.PierceRemaining = spec.Pierce;
            bolt.LifeSeconds = 4.0f;
            bolt.CollisionRadius = 0.9f;
        }
        else if (itemId == "NebulaBlaze")
        {
            // Nebula Blaze (Projectile 634): fast homing star.
            bolt.HomingRange = 18f;
            bolt.HomingSpeed = 20f;
            bolt.HomingTurn = 0.10f;
            bolt.LifeSeconds = 2.0f;
            bolt.CollisionRadius = 0.5f;
        }
        else if (itemId == "MeteorStaff")
        {
            // Meteor Staff (Projectile 424): piercing meteor with static immunity (17 ticks).
            bolt.UsesStaticNPCImmunity = true;
            bolt.ImmunityKey = "MeteorStaff";
            bolt.StaticHitCooldownSeconds = 17f / 60f;
            bolt.LifeSeconds = 2.5f;
            bolt.CollisionRadius = 0.7f;
        }
        else if (itemId == "WeatherPain")
        {
            // Vanilla Projectile 969: homes within 400 px at 8 px/tick, 15 pierce,
            // ignores 10 defense, 25-tick local NPC immunity, 570-tick lifetime.
            bolt.LifeSeconds = 570f / 60f;
            bolt.HomingRange = 400f * 0.03125f;
            bolt.HomingSpeed = 8f * 0.03125f * 60f;
            bolt.HomingTurn = 0.075f;
            bolt.RepeatHitCooldownSeconds = 25f / 60f;
            bolt.UsesLocalNPCImmunity = true;
            bolt.LocalHitCooldownSeconds = 25f / 60f;
            bolt.ArmorPenetration += 10;
            bolt.CollisionRadius = 0.8f;
        }
        _main.AddChild(bolt);
        return true;
    }

    private void FireSwordBeam(string itemId, int damage, int critChance = 0)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        (Color col, int pierce) = itemId switch
        {
            "Starfury" => (new Color(1f, 0.82f, 0.96f), 2),
            "TerraBlade" => (new Color(0.24f, 1.0f, 0.42f), 3),
            "StarWrath" => (new Color(1.0f, 0.78f, 0.25f), 4),
            _ => (new Color(1f, 0.42f, 0.88f), 4), // Meowmere
        };
        var beam = new MagicProjectile
        {
            Position = _camera3D.GlobalPosition + forward * 1.0f,
            Velocity = forward * 28f,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(itemId == "Starfury" ? 5f : 6.5f),
            PierceRemaining = pierce,
            BoltColor = col,
            Kind = DamageType.Melee,
            OwnerPlayer = this,
        };
        _main.AddChild(beam);
    }

    private bool TryFireBow(int bowDamage, int arrowCount = 1)
    {
        if (_camera3D == null || _main == null) return false;
        if (!ConsumeArrow()) return false;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spreadAxis = _camera3D.GlobalBasis.Y.Normalized();
        if (spreadAxis.LengthSquared() < 0.001f) spreadAxis = Vector3.Up;
        int arrowDamage = ComputeArrowDamageFromParts(bowDamage, 5 + ArrowAmmoFlatDamageBonus);
        for (int i = 0; i < arrowCount; i++)
        {
            float offset = arrowCount <= 1 ? 0f : (i - (arrowCount - 1) * 0.5f) * 0.075f;
            Vector3 dir = offset == 0f ? forward : forward.Rotated(spreadAxis, offset).Normalized();
            var arrow = new ArrowProjectile
            {
                Position = _camera3D.GlobalPosition + dir * 0.8f,
                Velocity = dir * 26.0f * ArrowSpeedMultiplier * QuiverVelocityMultiplier,
                Damage = arrowDamage, // WoodenArrow adds +5 vanilla ranged damage
                CritChance = RangedCritChance + SelectedItemCriticalBonus,
                ApplyDamageVariance = true,
                ArmorPenetration = SelectedItemPrefixArmorPenetration,
                Knockback = ApplySelectedPrefixKnockback(3.5f) * QuiverKnockbackMultiplier,
                OwnerPlayer = this,
            };
            _main.AddChild(arrow);
        }
        return true;
    }

    /// <summary>
    /// Eventide (FairyQueenRangedItem 4953): fires a five-arrow fan for one arrow; the middle
    /// arrow is vanilla Projectile 932 FairyQueenRangedItemShot with double damage and pierce 5.
    /// </summary>
    private bool TryFireEventide(int bowDamage)
    {
        if (_camera3D == null || _main == null) return false;
        if (!ConsumeArrow()) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spreadAxis = _camera3D.GlobalBasis.Y.Normalized();
        if (spreadAxis.LengthSquared() < 0.001f) spreadAxis = Vector3.Up;
        float[] angles = [-0.22f, -0.11f, 0f, 0.11f, 0.22f];
        int normalDamage = ComputeArrowDamageFromParts(bowDamage, 5 + ArrowAmmoFlatDamageBonus);
        int middleDamage = ComputeArrowDamageFromParts(bowDamage * 2,
            (5 + ArrowAmmoFlatDamageBonus) * 2);
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 dir = forward.Rotated(spreadAxis, angles[i]).Normalized();
            if (i == 2)
            {
                var special = new MagicProjectile
                {
                    Position = _camera3D.GlobalPosition + dir * 0.8f,
                    Velocity = dir * 30f * ArrowSpeedMultiplier * QuiverVelocityMultiplier,
                    Damage = middleDamage,
                    CritChance = RangedCritChance + SelectedItemCriticalBonus,
                    ApplyDamageVariance = true,
                    ArmorPenetration = SelectedItemPrefixArmorPenetration,
                    Knockback = ApplySelectedPrefixKnockback(2f) * QuiverKnockbackMultiplier,
                    PierceRemaining = 5,
                    BoltColor = new Color(1f, 0.72f, 0.95f),
                    Kind = DamageType.Ranged,
                    OwnerPlayer = this,
                    SpriteName = "Projectile_932",
                    TriggersPhantasmEcho = true,
                    SpriteFrames = 1,
                    SpritePixelWorldSize = 0.05f,
                    SpriteFps = 8f,
                };
                _main.AddChild(special);
            }
            else
            {
                var arrow = new ArrowProjectile
                {
                    Position = _camera3D.GlobalPosition + dir * 0.8f,
                    Velocity = dir * 26f * ArrowSpeedMultiplier * QuiverVelocityMultiplier,
                    Damage = normalDamage,
                    CritChance = RangedCritChance + SelectedItemCriticalBonus,
                    ApplyDamageVariance = true,
                    ArmorPenetration = SelectedItemPrefixArmorPenetration,
                    Knockback = ApplySelectedPrefixKnockback(2f) * QuiverKnockbackMultiplier,
                    OwnerPlayer = this,
                };
                _main.AddChild(arrow);
            }
        }
        return true;
    }

    /// <summary>
    /// Vanilla Terraria H-key Quick Heal: chooses the best healing potion in the inventory
    /// (minimizing overheal; Restoration Potion gets its vanilla -30 under-heal adjustment).
    /// </summary>
    public bool QuickHeal()
    {
        if (HasBuff("Stoned")) return false;
        if (Health >= EffectiveMaxHealth || Buffs.HasBuff("PotionSickness")) return false;
        int lifeDifference = EffectiveMaxHealth - Health;
        int bestSlot = -1;
        int bestDifference = -EffectiveMaxHealth;
        ItemType? bestType = null;
        for (int i = 0; i < Inventory.Main.Length; i++)
        {
            var stack = Inventory.Main[i];
            if (stack.IsEmpty || stack.Type is not { HealAmount: > 0 } type) continue;
            int num = type.HealAmount - lifeDifference;
            if (stack.ItemId == "RestorationPotion" && num < 0)
            {
                num += 30;
                if (num > 0) num = 0;
            }
            if (bestDifference < 0)
            {
                if (num > bestDifference)
                {
                    bestSlot = i;
                    bestDifference = num;
                    bestType = type;
                }
            }
            else if (num < bestDifference && num >= 0)
            {
                bestSlot = i;
                bestDifference = num;
                bestType = type;
            }
        }
        if (bestSlot < 0 || bestType == null) return false;
        string? bestItemId = Inventory.Main[bestSlot].ItemId;
        Inventory.RemoveItem(bestSlot, 1);
        if (bestItemId == "StrangeBrew")
        {
            ApplyStrangeBrewEffect();
            PlayItemUseOrSound(bestItemId, "Item_3");
            return true;
        }
        if (bestItemId == "BottledHoney")
        {
            ApplyBottledHoneyEffect();
            BottledHoneyUsesForTest++;
            PlayItemUseOrSound(bestItemId, "Item_3");
            return true;
        }
        Health = Math.Min(EffectiveMaxHealth, Health + bestType.HealAmount);
        if (!string.IsNullOrEmpty(bestType.BuffOnUse))
            ApplyBuff(bestType.BuffOnUse, bestType.BuffDuration ?? -1f);
        PlayItemUseOrSound(bestItemId, "Item_3");
        return true;
    }

    private void ApplyStrangeBrewEffect()
    {
        int heal = StrangeBrewHealOverrideForTest >= 0 ? StrangeBrewHealOverrideForTest : GD.RandRange(70, 120);
        Health = Math.Min(EffectiveMaxHealth, Health + heal);
        int delayTicks = StrangeBrewDelayTicksOverrideForTest >= 0
            ? StrangeBrewDelayTicksOverrideForTest : GD.RandRange(2400, 4200);
        ApplyBuff("PotionSickness", delayTicks / 60f);
        float roll = StrangeBrewImmuneRollOverrideForTest >= 0f ? StrangeBrewImmuneRollOverrideForTest : GD.Randf();
        int immuneTicks = roll <= 0.1f ? 240 : roll <= 0.3f ? 120 : roll <= 0.6f ? 60 : 0;
        if (immuneTicks > 0)
            _invincibilityTimer = Math.Max(_invincibilityTimer, immuneTicks / 60f);
    }

    /// <summary>
    /// Vanilla Player.StatusToNPC weapon-imbue effects (buff 71/73-79): Venom applies Acid Venom 5-9s +
    /// Potent Acid 1s; Cursed Flames 3-6s; Fire 3-6s; Gold Midas 2s; Ichor 10-19s; Nanites Confused 1-3s
    /// and +5% damage; Poison 5-9s; Party spawns confetti.
    /// </summary>
    private int ApplyFlaskImbueToEntity(Entity target, int damage, bool applyNaniteDamageBoost = true,
        bool isDirectMelee = true, bool applyMagmaStone = true)
    {
        if (target == null || target.IsDead) return damage;
        if (Buffs.HasBuff("WeaponImbueVenom"))
        {
            target.ApplyEntityDebuff("Venom", GD.RandRange(5, 9));
            target.ApplyEntityDebuff("PotentAcid", 1f);
        }
        else if (Buffs.HasBuff("WeaponImbueCursedFlames"))
            target.ApplyEntityDebuff("CursedInferno", GD.RandRange(3, 6));
        else if (Buffs.HasBuff("WeaponImbueFire"))
            target.ApplyEntityDebuff("OnFire", GD.RandRange(3, 6));
        else if (Buffs.HasBuff("WeaponImbueGold"))
            target.ApplyEntityDebuff("Midas", 2f);
        else if (Buffs.HasBuff("WeaponImbueIchor"))
            target.ApplyEntityDebuff("Ichor", GD.RandRange(10, 19));
        else if (Buffs.HasBuff("WeaponImbueNanites"))
        {
            target.ApplyEntityDebuff("Confused", GD.RandRange(1, 3));
            // Vanilla Player.cs applies GetNanoFlaskDamageBoost (1.05) only on direct melee hits,
            // not on whip / thrown-melee projectile status application.
            if (applyNaniteDamageBoost)
                damage = Math.Max(1, (int)(damage * 1.05f));
        }
        else if (Buffs.HasBuff("WeaponImbuePoison"))
            target.ApplyEntityDebuff("Poisoned", GD.RandRange(5, 9));
        else if (Buffs.HasBuff("WeaponImbueConfetti"))
            SpawnFlaskConfetti(target);
        if (applyMagmaStone)
            ApplyMagmaStoneMeleeProc(target, projectile: !isDirectMelee);
        return damage;
    }

    private void SpawnFlaskConfetti(Entity target)
    {
        var main = _main ?? (IsInsideTree() ? GetTree()?.CurrentScene as Main : null);
        if (main == null) return;
        Color[] palette =
        [
            new Color(1f, 0.35f, 0.45f), new Color(1f, 0.82f, 0.25f),
            new Color(0.35f, 0.85f, 1f), new Color(0.55f, 1f, 0.45f),
            new Color(0.85f, 0.45f, 1f),
        ];
        Color color = palette[GD.RandRange(0, palette.Length - 1)];
        entities.bosses.DeerclopsDustBurst.Spawn(
            main, target.GlobalPosition + Vector3.Up * 0.6f, 8, color, 1.6f, 0.45f, 0.45f, 0.075f,
            "party_flask_confetti");
    }

    /// <summary>Test/showcase helper: apply melee flask imbue to a target and return adjusted damage.</summary>
    public int ApplyFlaskImbueForTest(Entity target, int damage) => ApplyFlaskImbueToEntity(target, damage);

    /// <summary>
    /// Vanilla Terraria Quick Mana (Q here, since J is Journey Powers): restores mana from the
    /// first mana potion in the inventory and applies vanilla Mana Sickness.
    /// </summary>
    public bool QuickMana()
    {
        if (HasBuff("Stoned")) return false;
        // Vanilla QuickMana returns while manaPotionDelay > 0 (Mana Sickness active).
        if (HasBuff("ManaSickness")) return false;
        if (Mana >= EffectiveMaxMana) return false;
        for (int i = 0; i < Inventory.Main.Length; i++)
        {
            var stack = Inventory.Main[i];
            if (stack.IsEmpty || stack.Type is not { ManaAmount: > 0 } type) continue;
            string? itemId = stack.ItemId;
            Inventory.RemoveItem(i, 1);
            Mana = Math.Min(EffectiveMaxMana, Mana + type.ManaAmount);
            if (!string.IsNullOrEmpty(type.BuffOnUse))
                ApplyBuff(type.BuffOnUse, type.BuffDuration ?? -1f);
            PlayItemUseOrSound(itemId, "Item_3");
            return true;
        }
        return false;
    }

    /// <summary>
    /// Vanilla Terraria Quick Buff (B): consumes one of each beneficial buff-granting item in the
    /// inventory, skipping buffs already active or replaced by the same buff group.
    /// </summary>
    public bool QuickBuff()
    {
        if (HasBuff("Stoned")) return false;
        bool consumed = false;
        string? lastUsedItemId = null;
        for (int i = 0; i < Inventory.Main.Length; i++)
        {
            var stack = Inventory.Main[i];
            if (stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) continue;
            string itemId = stack.ItemId!;
            var type = ItemRegistry.Get(itemId);
            string? buffId = type.BuffOnUse;
            if (string.IsNullOrEmpty(buffId) || !BuffRegistry.Exists(buffId)) continue;
            var data = BuffRegistry.Get(buffId);
            if (data.Category != BuffCategory.Buff) continue;
            if (Buffs.HasBuff(buffId)) continue;
            bool sameGroupActive = false;
            if (!string.IsNullOrEmpty(data.Group))
            {
                foreach (var active in Buffs.ActiveBuffs)
                {
                    if (BuffRegistry.Get(active.BuffId).Group == data.Group)
                    {
                        sameGroupActive = true;
                        break;
                    }
                }
            }
            if (sameGroupActive) continue;
            ApplyBuff(buffId, type.BuffDuration ?? -1f);
            Inventory.RemoveItem(i, 1);
            lastUsedItemId = itemId;
            consumed = true;
        }
        if (consumed)
            PlayItemUseOrSound(lastUsedItemId, "Item_3");
        return consumed;
    }
}
