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
    /// <summary>Use the selected hotbar item — weapon swing, tool, or consumable.</summary>
    // ── Vanilla Item.UseSound playback helpers ────────────────────────

    /// <summary>
    /// Play the item's vanilla <c>Item.UseSound</c> (with its source volume,
    /// pitch variance and random Item_1/18/19 or trackable variant roll).
    /// Returns false when the item has no UseSound or playback is unavailable.
    /// </summary>
    private bool TryPlayItemUseSound(string? itemId, float volumeDb = 0f, float pitchOffset = 0f) =>
        !string.IsNullOrEmpty(itemId) &&
        SoundManager.PlayItemUse(itemId!, GlobalPosition, 1f, pitchOffset, volumeDb);

    private void PlayItemUseOrSound(
        string? itemId,
        string fallbackSound,
        float useVolumeDb = 0f)
    {
        if (TryPlayItemUseSound(itemId, useVolumeDb))
        {
            TryTriggerBoneGloveOnItemUse(itemId);
            return;
        }
        SoundManager.PlayLegacyNamedCue(fallbackSound, GlobalPosition);
        TryTriggerBoneGloveOnItemUse(itemId);
    }

    /// <summary>Positional variant of <see cref="PlayItemUseOrSound"/> for teleports that emit at two points.</summary>
    private void PlayItemUseOrSoundAt(
        string? itemId,
        Vector3 position,
        string fallbackSound,
        float useVolumeDb = 0f)
    {
        if (!string.IsNullOrEmpty(itemId) &&
            SoundManager.PlayItemUse(itemId!, position, 1f, 0f, useVolumeDb)) return;
        SoundManager.PlayLegacyNamedCue(fallbackSound, position);
    }

    private bool PlayItemUseOrSwing(items.ItemStack selected, float useVolumeDb = 0f, float pitchOffset = 0f)
    {
        TryTriggerBoneGloveOnItemUse(selected.ItemId);
        if (TryPlayItemUseSound(selected.ItemId, useVolumeDb, pitchOffset)) return true;
        // TheAxe plays its Item47 instrument note in the side-effect hook below.
        if (selected.ItemId == "TheAxe") return false;
        SoundManager.PlaySwing();
        return false;
    }

    private bool PlayItemUseOrBow(items.ItemStack selected, float useVolumeDb = 0f, float pitchOffset = 0f)
    {
        TryTriggerBoneGloveOnItemUse(selected.ItemId);
        if (TryPlayItemUseSound(selected.ItemId, useVolumeDb, pitchOffset)) return true;
        SoundManager.PlayBow();
        return false;
    }

    private bool PlayItemUseOrMagic(items.ItemStack selected, float useVolumeDb = 0f, float pitchOffset = 0f)
    {
        TryTriggerBoneGloveOnItemUse(selected.ItemId);
        if (TryPlayItemUseSound(selected.ItemId, useVolumeDb, pitchOffset)) return true;
        SoundManager.PlayMagic();
        return false;
    }

    private void PerformAttack(bool freshClick = false)
    {
        if (HasBuff("Stoned")) return;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty) return;
        var type = selected.Type;
        if (type == null) return;
        string? selectedId = selected.ItemId;

        // Vanilla Binoculars (1299) is a held tool, not an accessory and has no use action;
        // it only drives panning and the expanded spawn area while selected.
        if (selectedId == VanillaScopeRules.BinocularsItemId) return;
        // Vanilla Suspicious Looking Tentacle (3577): useStyle 4, useTime/Animation 20,
        // Item8; summons the buff-190 light pet (the 3D light pet follows while held).
        if (selectedId == "SuspiciousLookingTentacle")
        {
            PlayItemUseOrSound(selectedId, "Item_8");
            _useCooldown = Mathf.Max(_useCooldown, 20f / 60f);
            return;
        }

        // Smart Cursor item steps that use the resolved highlight instead of the camera ray
        // (Staff of Regrowth, grass seeds, Lawn Mower, Actuation Rod, paint tools).
        if (TryUseSmartCursorSpecialAction(selected)) return;
        // Vanilla ItemCheck_PlayInstruments side paths (TheAxe, SparkleGuitar, DrumStick)
        // that continue into or replace normal tool/magic item use.
        if (TryUseVanillaSideEffectInstrument(selected, freshClick)) return;

        // Vanilla WorldGen.PlaceTile staffOfRegrowthBonus: Staff of Regrowth / Acorn Axe
        // aimed directly at Dirt, Stone or GrayBrick converts it in place.
        if (selected.ItemId != null && SmartCursorHelper.IsStaffOfRegrowth(selected.ItemId))
        {
            int staffBoost = TileInteractionBoost(selected.ItemId, placement: true);
            using var staffHit = RaycastTerrain(TileInteractionRayDistanceBlocks(staffBoost));
            if (staffHit != null && IsInTileInteractionRange(staffHit.Position, staffBoost))
            {
                if (Blocks.IsHerbModel(_main.GetVoxelModel(staffHit.Position)))
                {
                    using var harvestTool = _main.Terrain.GetVoxelTool();
                    if (harvestTool != null && CutPlant(harvestTool, staffHit.Position))
                    {
                        _useCooldown = Mathf.Max(_useCooldown, 10f / 60f);
                        return;
                    }
                }
                if (TryApplyStaffOfRegrowth(staffHit.Position))
                {
                    SoundManager.PlayLegacyNamedCue("Dig_0", GlobalPosition);
                    _useCooldown = Mathf.Max(_useCooldown, 0.20f);
                    return;
                }
            }
        }

        // Alchemy herb seeds (Items 307..312, 2357) are Material items in this registry,
        // so route direct place attempts before category dispatch.
        if (selected.ItemId != null && SmartCursorHelper.IsHerbSeedItem(selected.ItemId))
        {
            if (TryPlaceBlock()) _useCooldown = Mathf.Max(_useCooldown, 10f / 60f);
            return;
        }
        // Rope-family items are Material/Block entries without createTile metadata in
        // items.json; route placement and Vanilla aiStyle 35 rope coil throws explicitly.
        if (selected.ItemId != null && RopeRules.IsRopeItem(selected.ItemId))
        {
            if (TryPlaceBlock()) _useCooldown = Mathf.Max(_useCooldown, 8f / 60f);
            return;
        }
        if (selected.ItemId != null && RopeRules.IsRopeCoilItem(selected.ItemId))
        {
            if (TryUseRopeCoil(selected.ItemId)) _useCooldown = Mathf.Max(_useCooldown, 20f / 60f);
            return;
        }

        // Vanilla PlaceThing_PaintScraper_LongMoss also works on directly aimed LongMoss,
        // independent of Smart Cursor targeting.
        if (selected.ItemId != null && SmartCursorHelper.IsPaintScraper(selected.ItemId) &&
            TryScrapePaintDirectAim(selected.ItemId))
        {
            _useCooldown = Mathf.Max(_useCooldown, 10f / 60f);
            return;
        }

        // Special tools / equipment activated directly from hotbar
        if (selected.ItemId != null && _main?.Wiring != null &&
            WiringSystem.IsWiringToolItem(selected.ItemId))
        {
            int wiringBoost = TileInteractionBoost(selected.ItemId, placement: true);
            using var wiringHit = RaycastTerrain(TileInteractionRayDistanceBlocks(wiringBoost));
            if (wiringHit != null)
            {
                Vector3I wiringTarget = selected.ItemId == "ActuationRod"
                    ? wiringHit.Position : wiringHit.PreviousPosition;
                bool wiringUsed = IsInTileInteractionRange(wiringTarget, wiringBoost) &&
                    TryPlaceWiringItemAt(wiringTarget, selected.ItemId);
                if (!wiringUsed && selected.ItemId == "WireCutter" && wiringTarget != wiringHit.Position &&
                    IsInTileInteractionRange(wiringHit.Position, wiringBoost))
                    wiringUsed = TryPlaceWiringItemAt(wiringHit.Position, selected.ItemId);
                if (wiringUsed)
                    _useCooldown = Mathf.Max(_useCooldown, 0.12f);
            }
            return;
        }
        if (selected.ItemId == "WoodFishingPole")
        {
            _main?.Fishing?.CastOrReel(this, _camera3D, _main.FluidSystem);
            return;
        }
        if (selected.ItemId is "BugNet" or "GoldenBugNet" or "FireproofBugNet")
        {
            _swingDuration = SwingDuration;
            _swingTimer = _swingDuration;
            PlayItemUseOrSwing(selected);
            bool caught = TryCatchAmbientCritter(selected.ItemId);
            _useCooldown = Mathf.Max(_useCooldown, caught ? 0.35f : 0.30f);
            return;
        }
        if (SpecialEquip?.IsHookItemId(selected.ItemId) == true)
        {
            FireGrapplingHook();
            return;
        }
        if (SpecialEquip?.IsMountItemId(selected.ItemId) == true)
        {
            ToggleMount();
            return;
        }
        if (selected.ItemId == "MechdusaSummon")
        {
            if (WorldPlan.Mechdusa && _main?.SpawnManager != null && !_main.SpawnManager.AnyMechdusaTargetAlive())
            {
                bool summoned = _main.Network?.IsClient == true
                    ? RequestMechdusaSpawn()
                    : _main.SpawnManager.SpawnMechdusaNearPlayer() != null;
                if (summoned)
                {
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    SoundManager.PlayBossRoar();
                    _useCooldown = Mathf.Max(_useCooldown, 0.5f);
                }
            }
            return;
        }
        if (selected.ItemId is "TeamHairDye" or "HairDyeRemover")
        {
            HairDyeId = selected.ItemId == "TeamHairDye" ? "TeamHairDye" : string.Empty;
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            RefreshAppearance();
            PlayItemUseOrSound(selectedId, "Menu_Tick");
            return;
        }
        if (selected.ItemId == "GoodieBag")
        {
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            OpenGoodieBag();
            SoundManager.PlayCoins();
            return;
        }
        if (selected.ItemId == "Present")
        {
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            OpenPresent();
            SoundManager.PlayCoins();
            return;
        }
        if (selected.ItemId == DeadCellsSwarmGrenadeItemId)
        {
            TryUseDeadCellsSwarmGrenade();
            return;
        }
        if (selected.ItemId == "HerbBag")
        {
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            OpenHerbBag();
            SoundManager.PlayCoins();
            return;
        }
        if (selected.ItemId == "CanOfWorms")
        {
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            OpenCanOfWorms();
            SoundManager.PlayCoins();
            return;
        }
        if (selected.ItemId == "Oyster")
        {
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            OpenOyster();
            SoundManager.PlayCoins();
            return;
        }
        if (selected.ItemId == "Bottle")
        {
            if (TryFillBottleWithHoney()) return;
        }
        // Recall/travel items are registered as materials/accessories in this project,
        // so handle them before category-specific weapon/block/consumable branches.
        if (selected.ItemId == "RodofDiscord")
        {
            TryUseRodOfDiscord();
            return;
        }
        if (IsRecallItemId(selected.ItemId))
        {
            TryBeginRecallItemUse(selected.ItemId);
            return;
        }
        if (selected.ItemId is "VoidLens" or "ClosedVoidBag")
        {
            UseVoidBag();
            return;
        }
        if (selected.ItemId is "PaperAirplaneA" or "PaperAirplaneB")
        {
            TryThrowPaperAirplane(selected.ItemId!);
            return;
        }
        if (selected.ItemId == "Football")
        {
            TryThrowFootball();
            return;
        }
        if (selected.ItemId == "ReleaseDoves")
        {
            TryThrowReleaseDoves();
            return;
        }
        // Vanilla glowstick-family items are Material entries in this registry, so route
        // their consumable throw (useTime 15, shootSpeed 6, noMelee) before category dispatch.
        if (selected.ItemId != null && TryUseGlowstick(selected.ItemId))
            return;
        // Vanilla voice override accessories / Whoopie Cushion play their voice sound from
        // the hotbar as well as while equipped; they are never consumed by use.
        if (selected.ItemId != null && TryUsePlayerVoiceOverrideItem(selected.ItemId))
            return;
        // Guide books are inventory-effect items toggled by right-click; left use does nothing.
        if (selected.ItemId != null && IsGuideBookItem(selected.ItemId))
            return;
        // Vanilla Fertilizer (5438) / Super Fertilizer (5518) are Material entries in this
        // registry, so route their consumable sapling-growth throws before category dispatch.
        if (selected.ItemId != null && TryUseFertilizer(selected.ItemId))
            return;
        var selectedPrefix = ItemPrefix.Get(selected.PrefixId);
        float prefixSpeed = selectedPrefix?.SpeedBonus ?? 0f;
        int baseDamage = ComputeSelectedWeaponBaseDamage(type);
        int weaponCritBonus = SelectedItemCriticalBonus;
        int weaponArmorPenetration = SelectedItemPrefixArmorPenetration;

        if (selected.ItemId is "SlimeStaff" or "ImpStaff" or "HornetStaff" or "OpticStaff" or "PygmyStaff" or "TempestStaff" or "EmpressBlade" or "Smolstar" or "RavenStaff" or "PirateStaff" or "XenoStaff" or "SpiderStaff" or "FlinxStaff" or "DeadlySphereStaff" or "StardustCellStaff" or "StardustDragonStaff" or "BabyBirdStaff" or "VampireFrogStaff" or "StormTigerStaff" or "AbigailsFlower" or "SanguineStaff" or "DeadCellsMushroomBoiSummonItem" or "ClayPotMinion" or "ForbiddenMinion")
        {
            // Vanilla summon staff useTime: 28 ticks for Slime/Pygmy/Raven, 22 for
            // Hornet Staff (Item 2364), 36 ticks for the rest.
            float summonUseTime = selected.ItemId is "SlimeStaff" or "PygmyStaff" or "RavenStaff"
                ? 28f / 60f : selected.ItemId == "HornetStaff" ? 22f / 60f : 36f / 60f;
            _useCooldown = Mathf.Max(_useCooldown, summonUseTime);
            SpawnPlayerMinionCore(selected.ItemId, ComputeSummonDamage(baseDamage), playSound: true);
            TryTriggerBoneGloveOnItemUse(selected.ItemId);
            return;
        }
        if (selected.ItemId is "MoonlordTurretStaff" or "RainbowCrystalStaff" or "HoundiusShootius" or "QueenSpiderStaff" or "StaffoftheFrostHydra" or "DeadCellsBarnacleSummonItem")
        {
            // Vanilla sentry staff useTime 30 ticks.
            _useCooldown = Mathf.Max(_useCooldown, 30f / 60f);
            SpawnPlayerSentry(selected.ItemId, ComputeSummonDamage(baseDamage));
            PlayItemUseOrMagic(selected);
            return;
        }
        if (selected.ItemId != null && Dd2SentryTower.ItemSpecs.ContainsKey(selected.ItemId))
        {
            // Vanilla DD2 sentry staff useTime 30 ticks.
            _useCooldown = Mathf.Max(_useCooldown, 30f / 60f);
            TryUseDd2SentryTower(selected.ItemId, ComputeSummonDamage(baseDamage));
            TryTriggerBoneGloveOnItemUse(selected.ItemId);
            return;
        }
        if (selected.ItemId is "EmptyBucket" or "WaterBucket" or "LavaBucket" or "HoneyBucket"
            or "BottomlessBucket" or "BottomlessLavaBucket" or "BottomlessHoneyBucket" or "BottomlessShimmerBucket")
        {
            // Vanilla bucket useTime 10 ticks.
            _useCooldown = Mathf.Max(_useCooldown, 10f / 60f);
            UseBucket(selected);
            return;
        }
        if (selected.ItemId == "PortalGun")
        {
            FirePortalGun(false);
            _useCooldown = 0.25f;
            return;
        }
        if (selected.ItemId is "PumpkinMoonMedallion" or "NaughtyPresent")
        {
            TryUseMoonEventSummon(selected);
            return;
        }
        if (selected.ItemId == "PirateMap")
        {
            TryUsePirateMap(selected);
            return;
        }
        if (selected.ItemId == "SnowGlobe")
        {
            TryUseSnowGlobe(selected);
            return;
        }
        if (selected.ItemId == "TorchGodsFavor")
        {
            TryUseTorchGodsFavor();
            return;
        }
        if (selected.ItemId is "Clentaminator" or "Clentaminator2")
        {
            if (TryUseClentaminator(selected.ItemId == "Clentaminator2"))
                _useCooldown = Mathf.Max(_useCooldown, 5f / 60f);
            return;
        }

        if (type.Category == ItemCategory.Weapon || type.Category == ItemCategory.Tool)
        {
            // Keybrand (671) / Phaseblades & Phasesabers: pressing Use while a
            // phaseblade-family projectile is active recalls it; vanilla
            // ItemCheck_CanUseItem blocks a new swing while the selected item's
            // exact shoot projectile type is active.
            if (selected.ItemId != null &&
                (selected.ItemId == KeybrandItemId || TryGetPhasebladeSpec(selected.ItemId, out _)) &&
                TryInterceptThrowableSwordRecall(selected.ItemId))
                return;
            // Beenade (Item 1130): thrown consumable, useTime 15, shootSpeed 6,
            // Projectile 183, ranged damage 12, knockback 1, no melee swing.
            if (selected.ItemId == "Beenade")
            {
                if (TryThrowBeenade(baseDamage, weaponCritBonus))
                {
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    _useCooldown = Mathf.Max(_useCooldown, 15f / 60f);
                    PlayItemUseOrSound(selectedId, "Item_1");
                }
                return;
            }
            // Vanilla thrown Weapon-category consumables: Shuriken (42), Throwing Knife
            // (279), Poisoned Knife (287), Bone Throwing Knife (3379), Spiky Ball (161),
            // Grenade (168), Sticky Grenade (2586), Bouncy Grenade (3116), Molotov
            // Cocktail (2590), Javelin (3094), Bone Javelin (3378) and water flasks;
            // one item is consumed per throw, never a melee swing.
            if (selected.ItemId != null &&
                TryUseThrownConsumableWeapon(selected.ItemId, baseDamage, weaponCritBonus))
                return;
            // Shadowflame Knife (3054) is a reusable thrown melee weapon (Projectile 497).
            if (selected.ItemId == "ShadowFlameKnife")
            {
                TryUseShadowFlameKnife(baseDamage, weaponCritBonus);
                return;
            }
            // Biome chest melee weapons: Vampire Knives (1569 / Projectile 304)
            // and Scourge of the Corruptor (1571 / Projectile 306).
            if (selected.ItemId is "VampireKnives" or "ScourgeoftheCorruptor")
            {
                if (TryUseVanillaBiomeChestMeleeWeapon(selected.ItemId, baseDamage, weaponCritBonus))
                    PlayItemUseOrSwing(selected);
                return;
            }
            // Daybreak (3543 / Projectile 636) reusable thrown solar spear.
            if (selected.ItemId == "DayBreak")
            {
                if (TryUseDaybreak(baseDamage, weaponCritBonus))
                    PlayItemUseOrSwing(selected);
                return;
            }
            // Solar Eruption (3473 / Projectile 611 + 612) sweeping solar chain.
            if (selected.ItemId == "SolarEruption")
            {
                if (TryUseSolarEruption(baseDamage, weaponCritBonus))
                    PlayItemUseOrSwing(selected);
                return;
            }
            // Medusa Head (3269 / Projectile 535 + 536): channeled held head.
            // ItemCheck_PayMana_ShouldSkipManaUse returns true for 3269, so the
            // initial use never pre-checks or deducts mana; the projectile consumes
            // 15 mana only when it fires a volley at enemies.
            if (selected.ItemId == "MedusaHead")
            {
                if (TryUseMedusaHead(baseDamage, weaponCritBonus))
                    TryTriggerBoneGloveOnItemUse(selected.ItemId);
                return;
            }
            // Vanilla ItemCheck_PayMana_GetManaCostToPay gates magic items before
            // ApplyItemTime/UseSound: insufficient mana does not swing, cast, or play sound.
            if (selected.ItemId != null)
            {
                int magicManaCost = GetMagicManaCost(selected.ItemId);
                if (magicManaCost >= 0 &&
                    (_camera3D == null || _main == null || !EnsureManaAvailableForCast(magicManaCost)))
                    return;
            }
            // Vanilla summonerWeaponSpeedBonus (Player.ApplyItemAnimation, whip branch): every
            // whip-hit player buff (SwordWhip/ScytheWhip/ThornWhip) speeds up ALL whip items,
            // not just the whip that applied the buff.
            bool isWhipItem = selected.ItemId != null &&
                selected.ItemId.EndsWith("Whip", StringComparison.Ordinal);
            float whipSpeed = isWhipItem ? WhipSpeedMultiplier : 1f;
            bool isShovel = MiningSystem.IsShovelTool(selected.ItemId);
            bool isMiningTool = isShovel || (type.Category == ItemCategory.Tool &&
                VanillaToolStats.TryGet(selected.ItemId, out ToolStats swingMiningStats) &&
                swingMiningStats.IsMiningTool);
            // Flamethrower (506) and Harpoon (160) are ranged weapons whose names do
            // not match the generic ranged-name exclusion list in UsesMeleeSpeedBonus;
            // they never scale with melee speed.
            bool explicitRangedSpecial = selected.ItemId is FlamethrowerItemId or HarpoonItemId;
            float meleeSpeed = !explicitRangedSpecial && UsesMeleeSpeedBonus(selected.ItemId, type)
                ? MeleeSpeedMultiplier : 1f;
            if (isMiningTool)
            {
                // Tool animation uses vanilla useAnimation; pickSpeed applies to pickaxes.
                // Gravedigger's Shovel (ItemID 4711) uses useTime 14 / useAnimation 22.
                _swingDuration = (isShovel
                    ? Mathf.Max(1, (int)(MiningSystem.GravediggerShovelAnimationTicks * PickSpeedMultiplier))
                    : ToolAnimationTicks(selected.ItemId)) / 60f;
            }
            else
            {
                // Vanilla Player.ApplyItemAnimation: meleeSpeed multiplies melee weapon animation/use
                // time; whips use summonerWeaponSpeedBonus; mining tools use their own useAnimation.
                _swingDuration = SwingDuration / Math.Max(0.25f, (1f + prefixSpeed) * whipSpeed * meleeSpeed);
            }
            _swingTimer = _swingDuration;
            if (selected.ItemId is "Starfury" or "TerraBlade" or "Meowmere" or "StarWrath")
            {
                // Vanilla useAnimation: 20 / 18 / 14 / 16 ticks (Starfury useTime 40).
                float swingTicks = selected.ItemId switch
                {
                    "Starfury" => 20f,
                    "Meowmere" => 14f,
                    "StarWrath" => 16f,
                    _ => 18f,
                };
                _swingDuration = swingTicks / 60f /
                    Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
                _swingTimer = _swingDuration;
            }
            if (selected.ItemId is "Arkhalis" or "Terragrim")
            {
                // Vanilla useAnimation 25 for both channeled held-flurry swords.
                _swingDuration = 25f / 60f /
                    Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
                _swingTimer = _swingDuration;
            }
            if (selected.ItemId == "PiercingStarlight")
            {
                // Vanilla Item 4923 useAnimation 18, useTime 6 (melee speed scales both).
                _swingDuration = 18f / 60f /
                    Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
                _swingTimer = _swingDuration;
            }
            if (selected.ItemId is "CrystalSerpent" or "WandofFrosting")
            {
                // Vanilla useAnimation 29 (Crystal Serpent) / 26 (Wand of Frosting).
                float magicAnimTicks = selected.ItemId == "CrystalSerpent" ? 29f : 26f;
                _swingDuration = magicAnimTicks / 60f /
                    Math.Max(0.25f, 1f + prefixSpeed);
                _swingTimer = _swingDuration;
            }
            if (selected.ItemId == KeybrandItemId)
            {
                // Vanilla Item 671 useAnimation 20, melee speed scaled.
                _swingDuration = KeybrandUseAnimationTicks / 60f /
                    Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
                _swingTimer = _swingDuration;
            }
            if (selected.ItemId != null &&
                TryGetPhasebladeSpec(selected.ItemId, out var phasebladeAnimationSpec))
            {
                // Phaseblade useAnimation 18 / Phasesaber 16, melee speed scaled.
                _swingDuration = phasebladeAnimationSpec.UseAnimationTicks / 60f /
                    Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
                _swingTimer = _swingDuration;
            }
            if (selected.ItemId == FlyingKnifeItemId)
            {
                // Vanilla Item 3030 useAnimation 15, melee speed scaled.
                _swingDuration = FlyingKnifeUseAnimationTicks / 60f /
                    Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
                _swingTimer = _swingDuration;
            }
            if (selected.ItemId == DeadCellsFlintItemId)
            {
                // Vanilla item 5462 useAnimation 15, melee speed scaled.
                _swingDuration = DeadCellsFlintUseAnimationTicks / 60f /
                    Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
                _swingTimer = _swingDuration;
            }
            if (selected.ItemId == LightningStrikeItemId)
            {
                // Vanilla DefaultToStaff(1117, 8f, 55, 30): useAnimation 55.
                _swingDuration = LightningStrikeUseTimeTicks / 60f /
                    Math.Max(0.25f, 1f + prefixSpeed);
                _swingTimer = _swingDuration;
            }
            if (selected.ItemId == DeadCellsKillingDeckItemId)
            {
                // Vanilla Item 5461: useAnimation 20 / useTime 20, magic prefix speed.
                _swingDuration = KillingDeckUseTimeTicks / 60f /
                    Math.Max(0.25f, 1f + prefixSpeed);
                _swingTimer = _swingDuration;
            }
            if (selected.ItemId is FlamethrowerItemId or HarpoonItemId)
            {
                // Vanilla useAnimation 30, ranged prefix use-speed scaled.
                _swingDuration = 30f / 60f /
                    Math.Max(0.25f, 1f + prefixSpeed);
                _swingTimer = _swingDuration;
            }
            if (selected.ItemId is "NightsEdge" or "Excalibur")
            {
                float swingTicks = selected.ItemId == "NightsEdge" ? 25f : 20f;
                _swingDuration = swingTicks / 60f /
                    Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
                _swingTimer = _swingDuration;
            }
            else if (TryGetClassicSwordTiming(selected.ItemId, out _, out float classicAnimTicks))
            {
                _swingDuration = classicAnimTicks / 60f /
                    Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
                _swingTimer = _swingDuration;
            }
            if (TryGetShortsword(selected.ItemId, out ShortswordDefinition shortswordTimingDef))
            {
                // Vanilla SetDefaults1(6): useTime == useAnimation (13/12/11/10 ticks).
                _swingDuration = shortswordTimingDef.UseTicks / 60f /
                    Math.Max(0.25f, (1f + prefixSpeed) * meleeSpeed);
                _swingTimer = _swingDuration;
            }
            float baseCooldown = selected.ItemId switch
            {
                "SDMG" => 0.085f,
                "Celeb2" => 0.10f,
                "LastPrism" or "LunarFlareBook" => 10f / 60f,
                "Terrarian" or "Kraken" or "Flairon" or "FlaironFlail" => 0.42f,
                "RedsYoyo" or "ValkyrieYoyo" => 25f / 60f,
                "FetidBaghnakhs" or "PsychoKnife" => 8f / 60f,
                "TrueExcalibur" => 18f / 60f,
                "TrueNightsEdge" => 32f / 60f,
                "Starfury" => 40f / 60f,
                "TerraBlade" => 18f / 60f,
                "Meowmere" => 14f / 60f,
                "StarWrath" => 16f / 60f,
                "Arkhalis" or "Terragrim" => 15f / 60f,
                "CopperShortsword" => 13f / 60f,
                "IronShortsword" or "TinShortsword" or "LeadShortsword" or
                    "SilverShortsword" => 12f / 60f,
                "TungstenShortsword" or "GoldShortsword" => 11f / 60f,
                "PlatinumShortsword" => 10f / 60f,
                "BubbleGun" => 9f / 60f,
                "RazorbladeTyphoon" => 40f / 60f,
                "PiercingStarlight" => 6f / 60f,
                "CrystalSerpent" => 29f / 60f,
                "MedusaHead" => 20f / 60f,
                "WandofFrosting" => 26f / 60f,
                "FlyingKnife" => 15f / 60f,
                "Keybrand" => 20f / 60f,
                "Flamethrower" => 6f / 60f,
                "SlimeGun" => 12f / 60f,
                "Harpoon" => 30f / 60f,
                "DeadCellsFlint" => 15f / 60f,
                "LightningStrike" => 55f / 60f,
                "DeadCellsKillingDeck" => 20f / 60f,
                "FairyQueenMagicItem" => 2f / 60f,
                "FairyQueenRangedItem" => 0.28f,
                "SparkleGuitar" => 6f / 60f,
                "EmpressBlade" => 0.36f,
                "PewMaticHorn" => 0.25f,
                "WeatherPain" => 45f / 60f,
                "LucyTheAxe" => 0.25f,
                "DD2SquireBetsySword" => 0.33f,
                "DD2BetsyBow" => 0.5f,
                "ApprenticeStaffT3" => 20f / 60f,
                "MonkStaffT3" => 0.5f,
                "DD2SquireDemonSword" => 0.33f,
                "MonkStaffT1" => 0.5f,
                "MonkStaffT2" => 0.45f,
                "DD2PhoenixBow" => 0.3f,
                "BookStaff" => 3f / 60f,
                // MagicWeaponSpec fallback items: vanilla Item.useTime / 60.
                "WandOfSparking" => 26f / 60f,
                "WaterBolt" => 17f / 60f,
                "BeeGun" => 12f / 60f,
                "WaspGun" => 18f / 60f,
                "BeeKeeper" => 20f / 60f,
                "LaserRifle" => 12f / 60f,
                "HeatRay" => 10f / 60f,
                "StaffofEarth" => 24f / 60f,
                "NettleBurst" => 25f / 60f,
                "LeafBlower" => 5f / 60f,
                // Pirate drops: vanilla useTime / 60.
                "Cutlass" => 16f / 60f,
                "CoinGun" => 8f / 60f,
                "DeadCellsBarrelLauncher" => 40f / 60f,
                // Martian drops: vanilla useTime / 60.
                "LaserMachinegun" => 20f / 60f,
                "ElectrosphereLauncher" => 12f / 60f,
                "Xenopopper" => 21f / 60f,
                "LaserDrill" => 6f / 60f,
                "ChargedBlasterCannon" => 20f / 60f,
                "InfluxWaver" => 20f / 60f,
                "ArcSurge" => 6f / 60f,
                // Moon event weapons: vanilla useTime / 60.
                "CandyCornRifle" => 0.15f,
                "JackOLanternLauncher" => 25f / 60f,
                "StakeLauncher" => 0.20f,
                "ChainGun" => 4f / 60f,
                "ElfMelter" => 0.10f,
                "SnowmanCannon" => 0.25f,
                "BatScepter" => 0.20f,
                "Razorpine" => 8f / 60f,
                "BlizzardStaff" => 5f / 60f,
                "TheHorsemansBlade" => 26f / 60f,
                "ChristmasTreeSword" => 23f / 60f,
                "NorthPole" => 0.50f,
                // Vanilla DefaultToWhip useTime: 4678 Durendal 28, 4679 Morning Star 35,
                // 4680 Dark Harvest 27 (ScytheWhip), 5473 Cobwhip 35, all others 30.
                "SwordWhip" => 28f / 60f,
                "MaceWhip" or "CobWhip" => 35f / 60f,
                "ScytheWhip" => 27f / 60f,
                "LeatherWhip" or "CoolWhip" or "FireWhip" or "ThornWhip" or "RainbowWhip" or
                "BoneWhip" or "CorruptWhip" or "CrimsonWhip" or "MeteorWhip" or "FlowerWhip" or
                "EelWhip" or "ConstellationWhip" or "MoonLordWhip" or "SlimeWhip" => 30f / 60f,
                // Guided/homing core magic staves: vanilla useTime / 60.
                "MagicMissile" => 22f / 60f,
                "RainbowRod" => 25f / 60f,
                "Flamelash" => 30f / 60f,
                "SpiritFlame" => 22f / 60f,
                "MeteorStaff" => 10f / 60f,
                "NebulaArcanum" => 30f / 60f,
                "NebulaBlaze" => 12f / 60f,
                _ => 0.28f,
            };
            if (TryGetClassicSwordTiming(selected.ItemId, out float classicUseTicks, out _))
                baseCooldown = classicUseTicks / 60f;
            if (MagicWeaponCatalog.TryGetUseTimeSeconds(selected.ItemId, out float catalogUseCooldown))
                baseCooldown = catalogUseCooldown;
            if (selected.ItemId != null &&
                TryGetPhasebladeSpec(selected.ItemId, out var phasebladeUseSpec))
                baseCooldown = phasebladeUseSpec.UseTimeTicks / 60f;
            // Vanilla whip refire follows itemAnimation (Projectile.MatchItemTimeToItemAnimation),
            // so the whip speed bonus scales the whip use cooldown too.
            if (isWhipItem)
                baseCooldown /= whipSpeed;
            bool rapidWeapon = selected.ItemId is "SDMG" or "Celeb2" or "LastPrism" or "LunarFlareBook" or "BubbleGun" or "FairyQueenMagicItem" or "SparkleGuitar" or "ChainGun" or "Razorpine" or "BlizzardStaff" or "ElfMelter" or "Flamethrower" or "LaserMachinegun" or "LaserDrill" or "ArcSurge" or "MeteorStaff" or "NebulaBlaze";
            // Vanilla fast melee weapons (useTime 8, or endgame swords down to 14 ticks):
            // with meleeSpeed up to 3x itemTime goes below the generic 0.12s/0.08s floors.
            bool ultraFastMelee = selected.ItemId is "FetidBaghnakhs" or "PsychoKnife" or
                "Starfury" or "TerraBlade" or "Meowmere" or "StarWrath" or
                "Arkhalis" or "Terragrim" or "NightsEdge" or "Excalibur" or
                "PiercingStarlight" or "Keybrand" or "DeadCellsFlint" ||
                (selected.ItemId != null && TryGetPhasebladeSpec(selected.ItemId, out _)) ||
                TryGetClassicSwordTiming(selected.ItemId, out _, out _) ||
                TryGetShortsword(selected.ItemId, out _);
            if (isMiningTool)
            {
                // Vanilla Player.ItemCheck_UseMiningTools: pickaxe branch uses
                // itemTime = (int)(useTime * pickSpeed); axe/hammer branches ApplyItemTime(useTime).
                // Gravedigger's Shovel UseShovel sets itemTime = (int)(useTime * pickSpeed).
                // Do not apply the generic 0.12s weapon floor to mining tools.
                int miningUseTicks = isShovel
                    ? Mathf.Max(1, (int)(MiningSystem.GravediggerShovelUseTicks * PickSpeedMultiplier))
                    : ToolUseTicks(selected.ItemId);
                _useCooldown = Math.Max(1f / 60f, miningUseTicks / 60f);
            }
            else
            {
                float useCooldown = baseCooldown / Math.Max(0.25f, 1f + prefixSpeed);
                if (type.Category == ItemCategory.Tool)
                    useCooldown *= PickSpeedMultiplier;
                else if (meleeSpeed != 1f)
                    useCooldown /= meleeSpeed;
                _useCooldown = Math.Max(
                    ultraFastMelee ? 1f / 60f : rapidWeapon ? 0.08f : 0.12f, useCooldown);
                if (MagicWeaponCatalog.Exists(selected.ItemId) || MagicWeaponSpec(selected.ItemId).BaseCost >= 0)
                    _useCooldown = Math.Max(1f / 60f, useCooldown);
            }
            if (selected.ItemId is "FetidBaghnakhs" or "PsychoKnife" or "TrueExcalibur" or "TrueNightsEdge")
            {
                // useAnimation == useTime for all four items (8/8, 8/8, 18/18, 32/32).
                _swingDuration = _useCooldown;
                _swingTimer = _useCooldown;
            }

            // Vanilla Player.ItemCheck_CutTiles Sickle (1786) branch: cut the targeted
            // plant first, then fall through to normal melee if no cuttable plant was hit.
            if (selected.ItemId == PlantDropRules.SickleItemId && TryUseSickleCut()) return;

            // Moon event ranged weapons (CandyCornRifle, JackOLanternLauncher, StakeLauncher,
            // ChainGun, SnowmanCannon, ElfMelter) consume their vanilla ammo.
            if (selected.ItemId != null && IsMoonEventGun(selected.ItemId))
            {
                if (TryFireMoonEventGun(selected.ItemId, baseDamage)) PlayItemUseOrBow(selected);
                return;
            }
            // Slime Gun (2610) / Projectile 406: non-damaging Slimed spray (aiStyle 60).
            if (selected.ItemId == SlimeGunItemId)
            {
                if (TryFireSlimeGun())
                    PlayItemUseOrSound(selected.ItemId, "Item_181");
                return;
            }
            // Flamethrower (506): consumes Gel and fires Projectile 85 (aiStyle 193).
            if (selected.ItemId == FlamethrowerItemId)
            {
                if (TryFireFlamethrower(baseDamage)) PlayItemUseOrBow(selected);
                return;
            }
            // Harpoon (160): autoReuse noMelee ranged spear, Projectile 23.
            if (selected.ItemId == HarpoonItemId)
            {
                if (TryFireHarpoon(baseDamage))
                    PlayItemUseOrSound(selected.ItemId, "Item_10");
                return;
            }
            // Pirate drops: Coin Gun fires 158/159/160/161 from coins; Dead Cells Barrel
            // Launcher fires Projectile 1023 bouncing explosive barrels.
            if (selected.ItemId == "CoinGun")
            {
                if (TryFireCoinGun(baseDamage)) PlayItemUseOrBow(selected);
                return;
            }
            if (selected.ItemId == "DeadCellsBarrelLauncher")
            {
                if (TryFireBarrelLauncher(baseDamage))
                    PlayItemUseOrSound(selected.ItemId, "Item_14");
                return;
            }
            // Martian drops: ElectrosphereLauncher consumes Rockets (Projectile 442 -> 443),
            // Xenopopper consumes Bullets (4-5 Projectile 444 bubbles that burst into shots).
            if (selected.ItemId == "ElectrosphereLauncher")
            {
                if (TryFireElectrosphereLauncher(baseDamage))
                    PlayItemUseOrSound(selected.ItemId, "Item_92");
                return;
            }
            if (selected.ItemId == "Xenopopper")
            {
                if (TryFireXenopopper(baseDamage, weaponCritBonus))
                    PlayItemUseOrSound(selected.ItemId, "Item_95");
                return;
            }
            // Ranged guns: SDMG consumes bullet ammo, Celebration Mk2 fires explosive rockets,
            // Pew-matic Horn converts bullets into Projectile 968 shots.
            if (selected.ItemId is "SDMG" or "Celeb2" or "PewMaticHorn")
            {
                if (TryFireGun(selected.ItemId, baseDamage)) PlayItemUseOrBow(selected);
                return;
            }
            // Thrown Melee yoyo/flail: flies out with authentic projectile sprite, hits and returns.
            if (selected.ItemId is "Terrarian" or "Kraken" or "Flairon" or "FlaironFlail" or "RedsYoyo" or "ValkyrieYoyo")
            {
                FireTerrarianYoyo(baseDamage, selected.ItemId);
                PlayItemUseOrSwing(selected);
                return;
            }

            // Flying Dragon (3827): swings and launches Projectile 684 energy forward.
            if (selected.ItemId == "DD2SquireBetsySword")
            {
                FireFlyingDragon(baseDamage, weaponCritBonus);
                PlayItemUseOrSwing(selected);
                return;
            }
            // Aerial Bane (3859): one arrow -> six Projectile 710 arrows; splits on hit.
            if (selected.ItemId == "DD2BetsyBow")
            {
                if (TryFireAerialBane(baseDamage, weaponCritBonus)) PlayItemUseOrBow(selected);
                return;
            }
            // Sky Dragon's Fury (3858): channeled melee sweep projectile 707.
            if (selected.ItemId == "MonkStaffT3")
            {
                FireSkyDragonsFury(baseDamage, weaponCritBonus);
                PlayItemUseOrSwing(selected);
                return;
            }
            // Sleepy Octopod (3835): spin attack + delayed ground smash Projectile 698 (3x damage, +25 crit).
            if (selected.ItemId == "MonkStaffT1")
            {
                FireSleepyOctopod(baseDamage, weaponCritBonus);
                PlayItemUseOrSwing(selected);
                return;
            }
            // Phantom Phoenix (3854): alternating arrows; every 3rd shot is a 2x damage phoenix projectile.
            if (selected.ItemId == "DD2PhoenixBow")
            {
                if (TryFirePhantomPhoenix(baseDamage, weaponCritBonus)) PlayItemUseOrBow(selected);
                return;
            }
            // Tsunami: vanilla bow that fires five arrows at once for one arrow consumed.
            if (selected.ItemId == "Tsunami")
            {
                if (TryFireBow(baseDamage, 5)) PlayItemUseOrBow(selected);
                return;
            }
            // Eventide (FairyQueenRangedItem 4953): five-arrow fan with a double-damage piercing middle shot (932).
            if (selected.ItemId == "FairyQueenRangedItem")
            {
                if (TryFireEventide(baseDamage)) PlayItemUseOrBow(selected);
                return;
            }
            // Ranged Bows: consume an arrow from Ammo slots first, then main inventory
            if (selected.ItemId != null && selected.ItemId.EndsWith("Bow", StringComparison.OrdinalIgnoreCase))
            {
                if (TryFireBow(baseDamage)) PlayItemUseOrBow(selected);
                return;
            }

            // Lunar Flare Book: three Projectile_645 flares fall from the sky onto the aimed point,
            // each exploding in a magic AoE when it lands.
            if (selected.ItemId == "LunarFlareBook")
            {
                int flareCost = ApplySelectedItemManaCost(9);
                bool fired = false;
                if (_main != null && Mana >= flareCost)
                {
                    Mana -= flareCost;
                    FireLunarFlares(baseDamage);
                    fired = true;
                }
                if (fired) PlayItemUseOrMagic(selected);
                return;
            }

            // Martian magic weapons: Laser Machinegun (2 Projectile 440 bolts), Charged Blaster
            // Cannon (Projectile 459 orb) and Arc Surge (instant Projectile 1122 lightning arcs).
            if (selected.ItemId is "LaserMachinegun" or "ChargedBlasterCannon" or "ArcSurge")
            {
                bool fired = selected.ItemId switch
                {
                    "LaserMachinegun" => TryFireLaserMachinegun(baseDamage),
                    "ChargedBlasterCannon" => TryFireChargedBlasterCannon(baseDamage),
                    _ => TryFireArcSurge(baseDamage),
                };
                if (fired)
                {
                    string sound = selected.ItemId switch
                    {
                        "LaserMachinegun" => "Item_91",
                        "ChargedBlasterCannon" => "Item_75",
                        _ => "Item_15",
                    };
                    PlayItemUseOrSound(selected.ItemId, sound);
                }
                return;
            }

            // Lightning Strike (6155 / Projectile 1117): stationary cursor-aimed
            // projectile that locks a target within 12 px and calls down a lightning bolt.
            if (selected.ItemId == LightningStrikeItemId)
            {
                if (TryCastLightningStrike(baseDamage, weaponCritBonus))
                    PlayItemUseOrMagic(selected);
                return;
            }

            // Killing Deck (5461 / Projectile 1024): killingCardFireType 0..3 cycles
            // 1 card, forward+reverse, 6-card fan, recall burst.
            if (selected.ItemId == DeadCellsKillingDeckItemId)
            {
                if (TryUseKillingDeck(baseDamage, weaponCritBonus))
                    PlayItemUseOrMagic(selected);
                return;
            }

            // Crystal Serpent (3209 / Projectile 521 + 522) and Wand of Frosting
            // (5147 / Projectile 979): custom projectiles with vanilla pierce,
            // OnKill shard burst and Frostburn status rolls.
            if (selected.ItemId is CrystalSerpentItemId or WandOfFrostingItemId)
            {
                int manaCost = GetMagicManaCost(selected.ItemId);
                if (manaCost < 0 || Mana < manaCost) return;
                Mana -= manaCost;
                if (selected.ItemId == CrystalSerpentItemId)
                    SpawnCrystalSerpentShot(baseDamage);
                else
                    SpawnWandOfFrostingShot(baseDamage);
                PlayItemUseOrMagic(selected);
                return;
            }

            // Magic Weapons: consume Mana and launch glowing 3D magic bolt!
            if (selected.ItemId != null)
            {
                if (TryCastMagicWeapon(selected.ItemId, baseDamage))
                {
                    if (selected.ItemId != "HiveWand") PlayItemUseOrMagic(selected);
                    return;
                }
                // A recognized magic weapon that failed to cast must not fall through
                // into melee swing/sound (e.g. insufficient mana).
                if (GetMagicManaCost(selected.ItemId) >= 0)
                    return;
            }

            // Moon event melee projectiles: Horseman's Blade (997 -> pumpkins), Christmas Tree
            // Sword (907 -> 335 shards), North Pole (342 -> 344 snowflakes).
            if (selected.ItemId is "TheHorsemansBlade" or "ChristmasTreeSword" or "NorthPole")
            {
                if (TryFireMoonEventMelee(selected.ItemId, baseDamage, weaponCritBonus))
                    PlayItemUseOrSwing(selected);
                return;
            }

            // Boomerang / chakram melee weapons (Projectile.cs aiStyle 3).
            if (selected.ItemId != null &&
                TryThrowBoomerangWeapon(selected.ItemId, baseDamage, weaponCritBonus))
            {
                PlayItemUseOrSwing(selected);
                return;
            }

            // Spear / jousting-lance melee weapons (Projectile.cs aiStyle 19 AI_019_Spears).
            // TryUseSpearWeapon handles PlayItemUseOrSwing itself so channeled lances do not
            // replay the use sound on held-use repeats.
            if (selected.ItemId != null &&
                TryUseSpearWeapon(selected.ItemId, baseDamage, weaponCritBonus))
                return;

            // Metal shortswords (useStyle 13, noMelee): spawn held aiStyle 161 stab
            // Projectile 938-945 along the aim direction.
            if (TryGetShortsword(selected.ItemId, out ShortswordDefinition shortswordDef))
            {
                FireShortswordStab(shortswordDef, baseDamage, weaponCritBonus);
                PlayItemUseOrSwing(selected);
                return;
            }

            // Dead Cells Flint (5462): channeled held Projectile 1040 charge; release
            // spawns Projectile 1043 slash and (at >=30 charge ticks) Projectile 1041 spikes.
            if (selected.ItemId == DeadCellsFlintItemId)
            {
                bool spawnedNew = TryUseDeadCellsFlintHeld(baseDamage, weaponCritBonus);
                if (spawnedNew) PlayItemUseOrSwing(selected);
                return;
            }

            // Flying Knife (3030): channeled aiStyle 9 Projectile 491 steering weapon.
            if (selected.ItemId == FlyingKnifeItemId)
            {
                if (TryUseFlyingKnifeProjectile(baseDamage, weaponCritBonus))
                    PlayItemUseOrSwing(selected);
                return;
            }

            // Starlight (4923): channeled held aiStyle 75 Projectile 927 stab.
            if (selected.ItemId == StarlightItemId)
            {
                TryUseStarlightHeld(selected.ItemId, baseDamage, weaponCritBonus);
                return;
            }

            // Arkhalis (3368) / Terragrim (4144): channeled held aiStyle 75 flurry
            // Projectile 595 / 735 centered on the player.
            if (selected.ItemId is "Arkhalis" or "Terragrim")
            {
                TryUseArkhalisHeld(selected.ItemId, baseDamage, weaponCritBonus);
                return;
            }

            // Night's Edge (273) fires two Projectile 972 aiStyle190 slashes; Excalibur
            // (368) fires Projectile 982 aiStyle190 gold slash.
            if (selected.ItemId is "NightsEdge" or "Excalibur")
            {
                FireClassicSwordProjectile(selected.ItemId, baseDamage, weaponCritBonus);
                PlayItemUseOrSwing(selected);
                return;
            }

            // True Excalibur (674) and True Night's Edge (675): shoot-every-use
            // aiStyle 190 spinning sword cones + True Night's Edge Projectile 973 blade.
            if (selected.ItemId is "TrueExcalibur" or "TrueNightsEdge")
            {
                FireTrueSwordWeapon(selected.ItemId, baseDamage, weaponCritBonus);
                PlayItemUseOrSwing(selected);
                return;
            }
            // Terra Blade (757): noMelee shootsEveryUse: Projectile 984 spinning slash
            // plus Projectile 985 Terra Beam (60 px/tick aiStyle 191 type 985).
            if (selected.ItemId == "TerraBlade")
            {
                FireTerraBladeWeapon(baseDamage, weaponCritBonus);
                PlayItemUseOrSwing(selected);
                return;
            }

            PlayItemUseOrSwing(selected);
            // Keybrand (671) and Phaseblades/Phasesabers: releasing Use while this
            // swing is active throws the weapon projectile (ShootsOnUseRelease).
            if (selected.ItemId != null &&
                (selected.ItemId == KeybrandItemId || TryGetPhasebladeSpec(selected.ItemId, out _)))
                NotifyThrowableSwordSwingStarted();

            bool isWhip = selected.ItemId != null && selected.ItemId.EndsWith("Whip", StringComparison.Ordinal);
            if (!isWhip && IsDontStarveMeleeWeapon(selected.ItemId))
                BeginDontStarveMeleeWeaponSwing(selected.ItemId);
            // Legendary shoot-melee swords with noMelee=false: swing plus vanilla
            // projectiles, then continue into the normal direct melee sphere cast.
            if (selected.ItemId == "Starfury")
                FireStarfuryStar(baseDamage, weaponCritBonus);
            else if (selected.ItemId == "Meowmere")
                FireMeowmereCat(baseDamage, weaponCritBonus);
            else if (selected.ItemId == "StarWrath")
                FireStarWrathStars(baseDamage, weaponCritBonus);
            // Influx Waver (2880): launches Projectile 451 that teleports between nearby foes.
            if (selected.ItemId == "InfluxWaver")
                FireInfluxWaverProjectile(baseDamage, weaponCritBonus);

            // Melee: sphere cast in front of the camera
            bool hitEntity = false;
            IDamageable? meleeHitTarget = null;
            var spaceState = GetWorld3D().DirectSpaceState;
            var origin = _camera3D.GlobalPosition;
            // Vanilla meleeScaleGlove scales melee item hitboxes by 1.1x (Player.ApplyMeleeScale).
            float meleeScale = isWhip ? 1f : MeleeScaleMultiplier;
            float range = (isWhip ? 4.2f * WhipRangeMultiplier : (selected.ItemId == "PiercingStarlight" ? 3.1f : 2.5f)) *
                meleeScale;

            var sphere = new SphereShape3D { Radius = 1.0f * meleeScale };
            var query = new PhysicsShapeQueryParameters3D
            {
                Shape = sphere,
                Transform = new Transform3D(Basis.Identity, origin - _camera3D.GlobalBasis.Z * range),
                CollisionMask = 1,
            };
            var results = spaceState.IntersectShape(query);
            int whipHitsThisSwing = 0;
            var whipHitIds = new System.Collections.Generic.HashSet<ulong>();

            foreach (var result in results)
            {
                var collider = result["collider"].As<Node>();
                if (collider is not entities.npcs.Npc && collider is IDamageable target && target != this && !target.IsDead)
                {
                    if (isWhip && !whipHitIds.Add(collider.GetInstanceId()))
                        continue;
                    int critChance = weaponCritBonus + MeleeCritChance;
                    // Vanilla Player.meleeCrit base 4 (Keybrand adds Item.crit 16;
                    // Phaseblade/Phasesaber items add Item.crit 0 -> 4% total).
                    if (!isWhip && selected.ItemId != null &&
                        (selected.ItemId == KeybrandItemId || TryGetPhasebladeSpec(selected.ItemId, out _)))
                        critChance += 4;
                    if (!isWhip && selected.ItemId == "PsychoKnife")
                        critChance = Mathf.Min(100, critChance + PsychoStealthBonusCrit);
                    bool crit = !isWhip && RollCritical(critChance);
                    int damage = isWhip ? ComputeSummonDamage(baseDamage) : ComputeMeleeDamage(baseDamage);
                    // Vanilla Player.cs 36609: Breaker Blade deals 2.5x damage to targets at
                    // >= 90% of max life, applied before Main.DamageVar (±15% in HealthComponent).
                    if (!isWhip && selected.ItemId == "BreakerBlade" && target is Entity breakerTarget)
                        damage = ApplyBreakerBladeBonusDamage(damage, breakerTarget);
                    // Vanilla Player.cs 36612: Ham Bat multiplies damage by 1 + 0.05 per
                    // WellFed tier (WellFed1/2/3) before Main.DamageVar.
                    if (!isWhip && selected.ItemId == HamBatItemId)
                        damage = ApplyHamBatFoodBuffDamage(damage);
                    // Vanilla Player.cs 36628: direct Keybrand hits also use
                    // NPC.KeyBrandStrike (up to 2x at <=10% life), before DamageVar.
                    if (!isWhip && selected.ItemId == KeybrandItemId && target is Entity keybrandTarget)
                        damage = ApplyKeybrandStrikeBonus(damage, keybrandTarget);
                    Vector3 knockbackDir = (target.GlobalPosition - GlobalPosition).Normalized();
                    float meleeKnockback = ApplySelectedPrefixKnockback(
                        type.KnockBack ?? 5f);
                    if (isWhip) meleeKnockback += MinionKnockbackBonus;
                    if (!isWhip && selected.ItemId == "PsychoKnife")
                        meleeKnockback *= PsychoStealthKnockbackMultiplier;
                    DamageType dmgKind = isWhip ? DamageType.Summon : DamageType.Melee;

                    // Hook: allow mods to modify item damage
                    if (selected.ItemId != null)
                        damage = HookManager.FireWithReturn<int>(
                            "ModifyItemDamage", selected.ItemId, damage, dmgKind, damage);

                    if (isWhip)
                    {
                        // Vanilla TagEffectStack.TryApplyTagToNPC (per-player maxTagEffects
                        // stack; keeps per-target timers for multiple stacked whip tags).
                        ApplyWhipTagToTarget(collider, selected.ItemId!);
                        if (selected.ItemId == "ConstellationWhip" &&
                            target is Entity constellationTarget)
                            TryTriggerConstellationWhipProc(constellationTarget, damage,
                                meleeKnockback);
                        whipHitsThisSwing++;
                    }

                    if (target is Entity flaskTarget)
                        damage = ApplyFlaskImbueToEntity(flaskTarget, damage,
                            applyNaniteDamageBoost: !isWhip, isDirectMelee: !isWhip, applyMagmaStone: !isWhip);
                    if (isWhip && target is Entity whipVictim)
                    {
                        // Vanilla whip Projectile uses local NPC immunity (-1 cooldown); each swing
                        // is a fresh projectile and bypasses the target's global 0.66s i-frame.
                        whipVictim.ReceiveDamage(damage, knockbackDir, meleeKnockback, dmgKind, playerAttack: true,
                            respectInvincibility: false, crit: false, rollDamageVariance: true,
                            armorPenetration: weaponArmorPenetration);
                    }
                    else
                    {
                        target.TakeDamage(damage, knockbackDir, meleeKnockback, dmgKind, crit, rollDamageVariance: true,
                            armorPenetration: weaponArmorPenetration);
                    }

                    // Hook: notify mods of item hit
                    if (selected.ItemId != null)
                        HookManager.Fire("OnHitEntity", selected.ItemId, target, damage, dmgKind);

                    // Don't Starve / Blood Moon melee on-hit effects: SlapHand sound,
                    // TentacleSpike Projectile 971, HamBat HeartyMeal kill buff, BatBat heal.
                    if (!isWhip && IsDontStarveMeleeWeapon(selected.ItemId) &&
                        target is Entity dontStarveTarget)
                        ApplyDontStarveMeleeWeaponHitEffects(selected.ItemId, dontStarveTarget, damage);

                    // Bee Keeper (1123): successful melee hit releases 1-3 homing bees.
                    if (!isWhip && selected.ItemId == "BeeKeeper" && target is Node3D beeKeeperTarget)
                        SpawnBeeKeeperBees(beeKeeperTarget.GlobalPosition + Vector3.Up * 0.7f,
                            knockbackDir, damage);
                    if (!isWhip && selected.ItemId == KeybrandItemId && target is Entity keybrandHit)
                        EmitKeybrandDirectHitDust(keybrandHit);
                    if (!isWhip && selected.ItemId != null &&
                        TryGetPhasebladeSpec(selected.ItemId, out var phasebladeHitSpec) &&
                        target is Entity phasebladeHit)
                        EmitPhasebladeDirectHitDust(phasebladeHit, phasebladeHitSpec.ProjectileId);

                    GD.Print($"[Player] Hit {collider.Name} for {damage} damage");
                    hitEntity = true;
                    meleeHitTarget ??= target;
                    if (!isWhip && selected.ItemId == "PsychoKnife")
                        ResetPsychoStealthOnHitOrHurt();
                    // Vanilla whips sweep their arc and can tag multiple enemies in one swing.
                    if (!isWhip)
                        break;
                    continue;
                }
                if (!isWhip)
                    continue;
            }
            if (isWhip)
            {
                WhipTargetsHitLastSwing = whipHitsThisSwing;
                if (TryBeginSnakeBandExtraWhipSwing(out string extraWhipItemId, out ItemStack extraWhipStack))
                    ExecuteSnakeBandExtraWhipSwing(extraWhipItemId, extraWhipStack);
            }
            // Ghastly Glaive (3836): striking an enemy summons a homing monk ghast (Projectile 700).
            if (hitEntity && selected.ItemId == "MonkStaffT2" && meleeHitTarget is Node3D ghastTarget &&
                _main != null && _camera3D != null)
            {
                Vector3 ghastOrigin = ghastTarget.GlobalPosition - _camera3D.GlobalBasis.Z.Normalized() * 1.2f +
                    _camera3D.GlobalBasis.X.Normalized() * (GD.Randf() < 0.5f ? -1.2f : 1.2f) + Vector3.Up * 0.9f;
                Vector3 ghastAim = (ghastTarget.GlobalPosition + Vector3.Up * 0.6f - ghastOrigin).Normalized();
                var ghast = new MagicProjectile
                {
                    Name = "MonkStaffGhast",
                    OwnerPlayer = this,
                    Position = ghastOrigin,
                    Velocity = ghastAim * 12f,
                    Damage = ComputeMeleeDamage(baseDamage),
                    CritChance = weaponCritBonus + MeleeCritChance,
                    ApplyDamageVariance = true,
                    ArmorPenetration = weaponArmorPenetration,
                    Knockback = ApplySelectedPrefixKnockback(7f),
                    PierceRemaining = 999,
                    BoltColor = new Color(0.62f, 0.86f, 1f),
                    Kind = DamageType.Melee,
                    SpriteName = "Projectile_700",
                    SpriteFrames = 4,
                    SpritePixelWorldSize = 0.03125f,
                    SpriteFps = 12f,
                    LifeSeconds = 1.0f,
                    CollisionRadius = 0.75f,
                };
                _main.AddChild(ghast);
                ghast.GlobalPosition = ghastOrigin;
            }

            if (!hitEntity && isShovel)
                TryUseGravediggerShovel();
            if (!hitEntity && type.Category == ItemCategory.Tool)
            {
                // Any tool with hammer power strikes walls (and altars) inside TryMineOrChop;
                // wall strikes override the cooldown to vanilla sItem.useTime / 2 there.
                TryMineOrChop();
            }
        }
        // Several explicit definitions (e.g. golden pirate furniture, UltrabrightTorch) are materials.
        // The placed mesh / torch registries determine whether their world action is placement.
        else if (type.Category == ItemCategory.Block || PlacedHouseItem.HasModel(selected.ItemId) ||
            MoonBossTrophyCatalog.TryGet(selected.ItemId, out _) ||
            TorchGodCatalog.IsTorchItem(selected.ItemId))
        {
            if (TryPlaceBlock())
                _useCooldown = Mathf.Max(_useCooldown, PlacementCooldownSeconds);
        }
        else if (type.Category == ItemCategory.Armor && !string.IsNullOrEmpty(selected.ItemId))
        {
            EquipSelectedArmor(selected.ItemId);
        }
        else if (type.Category == ItemCategory.Accessory && !string.IsNullOrEmpty(selected.ItemId))
        {
            EquipAccessory(selected.ItemId);
        }
        else if (type.Category == ItemCategory.Consumable)
        {
            if (TryUseProgressionBossSummonItem(selected))
                return;
            if (selected.ItemId != null && BossCatalog.BossForSummonItem(selected.ItemId) is { } comBossId &&
                selected.ItemId is "TruffleWorm" or "EmpressButterfly")
            {
                _main?.SpawnManager?.SpawnBossNearPlayer(comBossId!);
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                return;
            }
            if (selected.ItemId != null && BossCatalog.IsBossBag(selected.ItemId))
            {
                string bagId = selected.ItemId;
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                BossCatalog.OpenBossBag(bagId, this);
                SoundManager.PlayCoins();
                return;
            }
            if (selected.ItemId == "MoneyTrough")
            {
                // Vanilla Item 3213: useTime/useAnimation 28 ticks, spawn Projectile 525.
                if (UseMoneyTrough())
                    _useCooldown = Mathf.Max(_useCooldown, 28f / 60f);
                return;
            }
            if (selected.ItemId == "LifeCrystal")
            {
                if (HealthMax < 400)
                {
                    HealthMax = Math.Min(400, HealthMax + 20);
                    Health = Math.Min(EffectiveMaxHealth, Health + 20);
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    PlayItemUseOrSound(selectedId, "Item_4");
                }
                return;
            }
            if (selected.ItemId == "ManaCrystal")
            {
                if (ManaMax < 200)
                {
                    ManaMax = Math.Min(200, ManaMax + 20);
                    Mana = Math.Min(EffectiveMaxMana, Mana + 20);
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    PlayItemUseOrSound(selectedId, "Item_29");
                }
                return;
            }
            if (selected.ItemId == "DD2ElderCrystal")
            {
                // Vanilla tile 466 interaction: place the carried crystal on a nearby stand.
                TryPlaceEterniaCrystal();
                return;
            }
            if (selected.ItemId == "ChumBucket")
            {
                // Vanilla ItemID 4608: consumable throw (Projectile 820, shootSpeed 7, useTime 19).
                ThrowChumBucket();
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                _useCooldown = Mathf.Max(_useCooldown, 19f / 60f);
                return;
            }
            if (selected.ItemId == "GelBalloon")
            {
                ThrowGelBalloon();
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                return;
            }
            if (selected.ItemId is "LovePotion" or "StinkPotion")
            {
                // Vanilla ItemID 2352/2353: throw Projectile 370/371 (useTime 15 ticks).
                ThrowAffectionPotion(selected.ItemId);
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                _useCooldown = Mathf.Max(_useCooldown, 15f / 60f);
                return;
            }
            if (selected.ItemId == "RecallPotion")
            {
                // Vanilla ItemID 2350: one-shot teleport home, no Potion Sickness.
                BeginRecallPotionUse("RecallPotion", Inventory.SelectedIndex);
                return;
            }
            if (selected.ItemId == "TeleportationPotion")
            {
                // Vanilla ItemID 2351: random-location teleport, no buff.
                UseTeleportationPotion();
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                _useCooldown = Mathf.Max(_useCooldown, 17f / 60f);
                return;
            }
            if (selected.ItemId == "PotionOfReturn")
            {
                // Vanilla ItemID 4870: recall home and create a one-round-trip return portal.
                BeginRecallPotionUse("PotionOfReturn", Inventory.SelectedIndex);
                return;
            }
            if (selected.ItemId == "GenderChangePotion")
            {
                // Vanilla ItemID 2756: toggle male/female character flag.
                UseGenderChangePotion();
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                _useCooldown = Mathf.Max(_useCooldown, 17f / 60f);
                return;
            }
            if (selected.ItemId == "WormholePotion")
            {
                // Vanilla ItemID 2997: teleport to a multiplayer teammate; unusable/unconsumed without one.
                if (TryUseWormholePotion())
                {
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    _useCooldown = Mathf.Max(_useCooldown, 17f / 60f);
                }
                return;
            }
            if (selected.ItemId == "RedPotion")
            {
                // Vanilla ItemID 678 (normal world): 11 debuffs for 216000 ticks = 3600s.
                UseRedPotion();
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                _useCooldown = Mathf.Max(_useCooldown, 17f / 60f);
                return;
            }
            if (selected.ItemId == "StrangeBrew")
            {
                // Vanilla ItemID 3001: random 70-120 heal, 40-70s Potion Sickness and
                // 60/120/240-tick invulnerability roll (10%/20%/30%).
                if (!Buffs.HasBuff("PotionSickness"))
                {
                    ApplyStrangeBrewEffect();
                    PlayItemUseOrSound(selectedId, "Item_3");
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                }
                return;
            }
            if (selected.ItemId == "BottledHoney")
            {
                TryUseBottledHoney();
                return;
            }
            // Vanilla baseline buff potions (Items 289/290/292/293): useTime 17,
            // Item_3, 480-second buffs (28800 ticks).
            if (selected.ItemId != null && TryUseBasicBuffPotion(selected.ItemId, type))
                return;
            if (type.HealAmount > 0)
            {
                // Vanilla ItemCheck + ApplyPotionDelay: healing consumables are blocked while
                // their Potion Sickness buff (21) is active and consume immediately when used.
                bool potionSicknessActive = !string.IsNullOrEmpty(type.BuffOnUse) && Buffs.HasBuff(type.BuffOnUse);
                if (!potionSicknessActive)
                {
                    Health = Math.Min(EffectiveMaxHealth, Health + type.HealAmount);
                    if (!string.IsNullOrEmpty(type.BuffOnUse))
                        ApplyBuff(type.BuffOnUse, type.BuffDuration ?? -1f);
                    PlayItemUseOrSound(selectedId, "Item_3");
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                }
                return;
            }
            if (type.ManaAmount > 0)
            {
                if (Mana < EffectiveMaxMana)
                {
                    Mana = Math.Min(EffectiveMaxMana, Mana + type.ManaAmount);
                    if (!string.IsNullOrEmpty(type.BuffOnUse))
                        ApplyBuff(type.BuffOnUse, type.BuffDuration ?? -1f);
                    PlayItemUseOrSound(selectedId, "Item_3");
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                }
                return;
            }
            if (selected.ItemId is "Bomb" or "Dynamite")
            {
                if (DetonateExplosive(selected.ItemId == "Dynamite" ? 3 : 2))
                {
                    PlayItemUseOrSound(selectedId, "Item_1");
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                }
                return;
            }
            if (selected.ItemId == "PurificationPowder")
            {
                if (UsePurificationPowder())
                {
                    PlayItemUseOrSound(selectedId, "Item_1");
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                }
                return;
            }
            if (selected.ItemId != null && PlayerAppearance.IsDyeItem(selected.ItemId))
            {
                AppliedDyeId = selected.ItemId;
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                RefreshAppearance();
                PlayItemUseOrSound(selectedId, "Menu_Tick");
                return;
            }
            if (type.BuffOnUse != null)
                ApplyBuff(type.BuffOnUse, type.BuffDuration ?? -1f);
            PlayItemUseOrSound(selectedId, "Item_3");
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        }
    }

    /// <summary>Bomb/Dynamite: break a cube-ish sphere of voxels around the camera target.</summary>
    private bool DetonateExplosive(int radius)
    {
        if (_main?.Terrain == null || _camera3D == null) return false;
        var hit = RaycastTerrain(14f);
        Vector3I center;
        if (hit != null)
        {
            center = hit.Position;
        }
        else
        {
            Vector3 ahead = _camera3D.GlobalPosition - _camera3D.GlobalBasis.Z * 2.5f;
            center = (Vector3I)_main.Terrain.ToLocal(ahead).Floor();
        }
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int radiusSq = radius * radius;
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
                for (int dz = -radius; dz <= radius; dz++)
                {
                    if (dx * dx + dy * dy + dz * dz > radiusSq) continue;
                    Vector3I cell = center + new Vector3I(dx, dy, dz);
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    string blockId = Blocks.Id(model);
                    if (string.IsNullOrEmpty(blockId) || blockId == "Air") continue;
                    RemoveTerrainCell(tool, cell);
                }
        SoundManager.PlayLegacyNamedCue("Item_14", GlobalPosition);
        return true;
    }

    private static readonly (string Id, string Mode)[] ClentaminatorSolutions =
    [
        ("GreenSolution", "Purify"),
        ("BlueSolution", "Hallow"),
        ("PurpleSolution", "Corruption"),
        ("DarkBlueSolution", "Mushroom"),
        ("RedSolution", "Crimson"),
        ("SandSolution", "Sand"),
        ("SnowSolution", "Snow"),
        ("DirtSolution", "Dirt"),
    ];

    /// <summary>
    /// Clentaminator / Terraformer (Item 779 / 5134): consumes one Solution ammo item and sprays
    /// a 2-block (Terraformer 4-block) conversion sphere at the terrain target. Green Solution
    /// purifies Hallow/Corruption/Crimson blocks; Blue/Purple/Red spread their respective biome.
    /// </summary>
    private bool TryUseClentaminator(bool terraformer)
    {
        if (_main?.Terrain == null) return false;
        string solutionId = string.Empty;
        string mode = string.Empty;
        foreach (var (id, conversion) in ClentaminatorSolutions)
        {
            if (Inventory.CountItem(id) <= 0) continue;
            solutionId = id;
            mode = conversion;
            break;
        }
        if (string.IsNullOrEmpty(solutionId)) return false;
        using var hit = RaycastTerrain(terraformer ? 24f : 18f);
        if (hit == null) return false;
        var progress = _main.GetNodeOrNull<WorldProgress>("WorldProgress");
        if (progress == null) return false;
        progress.ConvertArea(hit.Position, terraformer ? 4 : 2, mode);
        Inventory.ConsumeItem(solutionId, 1);
        PlayItemUseOrSound(terraformer ? "Clentaminator2" : "Clentaminator", "Item_16");
        return true;
    }

    /// <summary>Purification Powder: cleanse Corruption/Crimson/Hallow blocks near the target.</summary>
    private bool UsePurificationPowder()
    {
        if (_main?.Terrain == null) return false;
        var hit = RaycastTerrain(12f);
        if (hit == null) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        const int radius = 4;
        int converted = 0;
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
                for (int dz = -radius; dz <= radius; dz++)
                {
                    if (dx * dx + dy * dy + dz * dz > radius * radius) continue;
                    Vector3I cell = hit.Position + new Vector3I(dx, dy, dz);
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    int next = WorldConvertRules.ConvertModel(model, WorldConvertRules.Purify);
                    if (next == model) continue;
                    tool.SetVoxel(cell, (ulong)next);
                    _main.Persistence?.RecordVoxelEdit(cell, next);
                    _main.Network?.NotifyLocalVoxelEdit(cell, next);
                    _main.MossSystem?.NotifyBlockChanged(cell, next);
                    converted++;
                }
        if (converted == 0) return false;
        SoundManager.PlayLegacyNamedCue("Item_16", GlobalPosition);
        return true;
    }

    private bool TryCatchAmbientCritter(string itemId)
    {
        if (_main?.Terrain == null || _camera3D == null) return false;
        Vector3 from = _camera3D.GlobalPosition;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        float reach = itemId == "GoldenBugNet" ? 7.5f : 6.0f;
        float limit = reach;
        var wallHit = RaycastTerrain(reach);
        if (wallHit != null) limit = Mathf.Clamp(wallHit.Distance / Constants.BlockSize + 0.5f, 1.0f, reach);
        Vector3 end = from + forward * limit;
        AmbientCritter? best = null;
        float bestPath = float.PositiveInfinity;
        foreach (Node node in GetTree().GetNodesInGroup("ambient_critters"))
        {
            if (node is not AmbientCritter critter || critter.IsQueuedForDeletion() || critter.IsDead) continue;
            if (!critter.Catchable) continue;
            if (critter.GlobalPosition.DistanceTo(GlobalPosition) > 8.0f) continue;
            Vector3 center = critter.GlobalPosition + Vector3.Up * 0.12f;
            Vector3 closest = Geometry3D.GetClosestPointToSegment(center, from, end);
            float radius = 0.85f;
            var collider = critter.HitCollider?.Shape as BoxShape3D;
            if (collider != null) radius = Mathf.Max(0.55f, Mathf.Max(collider.Size.X, collider.Size.Z) * 0.9f);
            if (center.DistanceTo(closest) > radius) continue;
            float path = from.DistanceTo(closest);
            if (path >= bestPath) continue;
            best = critter;
            bestPath = path;
        }
        if (best == null) return false;
        // Vanilla NPC.CatchNPC special-cases the Mystic Frog (687): it teleports away
        // instead of dropping a caught item, or poofs if no teleport spot is available.
        if (best.TypeId == "BoundTownSlimeYellow")
        {
            bool escaped = false;
            if (_main?.Terrain != null)
            {
                using var tool = _main.Terrain.GetVoxelTool();
                if (tool != null)
                {
                    for (int attempt = 0; attempt < 12; attempt++)
                    {
                        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
                        float distance = (float)GD.RandRange(7.0, 12.0);
                        Vector3 target = best.GlobalPosition +
                            new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                        using var hit = tool.Raycast(target + Vector3.Up * 8f, Vector3.Down, 16f);
                        if (hit == null) continue;
                        Vector3 candidate = _main.Terrain.ToGlobal(
                            (Vector3)hit.Position + new Vector3(0.5f, 1.1f, 0.5f));
                        if (candidate.DistanceTo(GlobalPosition) < 4.0f) continue;
                        best.GlobalPosition = candidate;
                        best.Velocity = Vector3.Zero;
                        escaped = true;
                        break;
                    }
                }
            }
            if (!escaped) best.QueueFree();
            SoundManager.PlayLegacyNamedCue("Item_10", GlobalPosition);
            return true;
        }
        string catchItem = best.CatchItemId;
        best.QueueFree();
        if (!string.IsNullOrEmpty(catchItem))
            _main.SpawnManager?.SpawnDroppedItem(catchItem, 1, GlobalPosition + Vector3.Up * 0.8f);
        SoundManager.PlayLegacyNamedCue("Item_10", GlobalPosition);
        return true;
    }

    public bool TryCatchAmbientCritterWithNetForTest(string itemId) => TryCatchAmbientCritter(itemId);

    private bool TryFillBottleWithHoney()
    {
        var hit = RaycastTerrain(6f);
        if (hit == null || _main?.Terrain == null) return false;
        string blockId = _main.GetVoxelBlockId(hit.Position);
        if (blockId is not ("HoneyBlock" or "CrispyHoneyBlock")) return false;
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        Inventory.AddItem("BottledHoney", 1);
        SoundManager.PlaySplash();
        return true;
    }
}
