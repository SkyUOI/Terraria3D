using Terraria3D.buffs;

namespace Terraria3D.content.vanilla.world;

/// <summary>Potion, food and debuff definitions.</summary>
internal static class VanillaBuffs
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddBuff("MonsterBanner", new BuffData("MonsterBanner", BuffCategory.Buff, 2f / 60f, Cancelable: false));

        // Potion buffs
        mod.AddBuff("Regeneration", new BuffData(
            Name: "Regeneration",
            Category: BuffCategory.Buff,
            DefaultDuration: 300f,
            Effects: new BuffEffect(HealthRegenPerSec: 2f)));

        mod.AddBuff("Swiftness", new BuffData(
            Name: "Swiftness",
            Category: BuffCategory.Buff,
            DefaultDuration: 240f,
            Effects: new BuffEffect(SpeedMultiplier: 0.25f)));

        mod.AddBuff("Ironskin", new BuffData(
            Name: "Ironskin",
            Category: BuffCategory.Buff,
            DefaultDuration: 240f,
            Effects: new BuffEffect(DefenseBonus: 8)));

        mod.AddBuff("ManaRegeneration", new BuffData(
            Name: "Mana Regeneration",
            Category: BuffCategory.Buff,
            DefaultDuration: 120f,
            Effects: new BuffEffect(ManaRegenPerSec: 2f)));

        // Remaining vanilla buff potions (Item.cs buffType 7/104/110/112/113/114/115/117).
        mod.AddBuff("MagicPower", new BuffData(
            Name: "Magic Power",
            Category: BuffCategory.Buff,
            DefaultDuration: 240f,
            Effects: new BuffEffect(MagicDamageBonus: 0.20f)));

        mod.AddBuff("Mining", new BuffData(
            Name: "Mining",
            Category: BuffCategory.Buff,
            DefaultDuration: 600f,
            Effects: new BuffEffect(PickSpeedReduction: 0.25f)));

        mod.AddBuff("Summoning", new BuffData(
            Name: "Summoning",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f,
            Effects: new BuffEffect(MaxMinionsBonus: 1)));

        mod.AddBuff("AmmoReservation", new BuffData(
            Name: "Ammo Reservation",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f,
            Effects: new BuffEffect(AmmoSaveChance: 0.20f)));

        mod.AddBuff("Lifeforce", new BuffData(
            Name: "Lifeforce",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f,
            Effects: new BuffEffect(MaxHealthPercentBonus: 0.20f)));

        mod.AddBuff("Endurance", new BuffData(
            Name: "Endurance",
            Category: BuffCategory.Buff,
            DefaultDuration: 240f,
            Effects: new BuffEffect(DamageReduction: 0.10f)));

        mod.AddBuff("Rage", new BuffData(
            Name: "Rage",
            Category: BuffCategory.Buff,
            DefaultDuration: 240f,
            Effects: new BuffEffect(CritBonus: 10)));

        mod.AddBuff("Wrath", new BuffData(
            Name: "Wrath",
            Category: BuffCategory.Buff,
            DefaultDuration: 240f,
            Effects: new BuffEffect(DamageMultiplier: 0.10f)));

        // Utility buff potions (Item.cs buffType 1/4/13/16/105/106/109/121/122/123).
        mod.AddBuff("ObsidianSkin", new BuffData(
            Name: "Obsidian Skin",
            Category: BuffCategory.Buff,
            DefaultDuration: 360f));

        mod.AddBuff("Gills", new BuffData(
            Name: "Gills",
            Category: BuffCategory.Buff,
            DefaultDuration: 240f));

        mod.AddBuff("Battle", new BuffData(
            Name: "Battle",
            Category: BuffCategory.Buff,
            DefaultDuration: 420f));

        mod.AddBuff("Archery", new BuffData(
            Name: "Archery",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f,
            Effects: new BuffEffect(ArrowDamageBonus: 0.10f)));

        mod.AddBuff("Heartreach", new BuffData(
            Name: "Heartreach",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f));

        mod.AddBuff("Calm", new BuffData(
            Name: "Calm",
            Category: BuffCategory.Buff,
            DefaultDuration: 720f));

        mod.AddBuff("Flipper", new BuffData(
            Name: "Flipper",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f));

        mod.AddBuff("Fishing", new BuffData(
            Name: "Fishing",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f,
            Effects: new BuffEffect(FishingPowerBonus: 15)));

        mod.AddBuff("Sonar", new BuffData(
            Name: "Sonar",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f));

        mod.AddBuff("Crate", new BuffData(
            Name: "Crate",
            Category: BuffCategory.Buff,
            DefaultDuration: 240f));

        // Stealth/light/variance potion buffs (Item.cs buffType 8/10/11/12/376) and Luck (buff 257).
        mod.AddBuff("Featherfall", new BuffData(
            Name: "Featherfall",
            Category: BuffCategory.Buff,
            DefaultDuration: 600f));

        mod.AddBuff("Invisibility", new BuffData(
            Name: "Invisibility",
            Category: BuffCategory.Buff,
            DefaultDuration: 180f));

        mod.AddBuff("Shine", new BuffData(
            Name: "Shine",
            Category: BuffCategory.Buff,
            DefaultDuration: 600f));

        mod.AddBuff("NightOwl", new BuffData(
            Name: "Night Owl",
            Category: BuffCategory.Buff,
            DefaultDuration: 600f));

        mod.AddBuff("LesserLucky", new BuffData(
            Name: "Lucky",
            Category: BuffCategory.Buff,
            DefaultDuration: 300f));

        mod.AddBuff("Lucky", new BuffData(
            Name: "Lucky",
            Category: BuffCategory.Buff,
            DefaultDuration: 600f));

        mod.AddBuff("GreaterLucky", new BuffData(
            Name: "Lucky",
            Category: BuffCategory.Buff,
            DefaultDuration: 900f));

        mod.AddBuff("TorchGodPotion", new BuffData(
            Name: "Torch Blessing",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f));

        // Junimo pet buff (buff 345 "Junimo"): permanent while Stardrop is carried/equipped.
        mod.AddBuff("JunimoPet", new BuffData(
            Name: "Junimo",
            Category: BuffCategory.Buff,
            DefaultDuration: 0f,
            Cancelable: false));

        // Warmth potion buff (buff 124 "Warmth", 54000 ticks = 900s).
        mod.AddBuff("Warmth", new BuffData(
            Name: "Warmth",
            Category: BuffCategory.Buff,
            DefaultDuration: 900f));

        // Thorns (buff 14) and Titan (buff 108) combat potion buffs.
        mod.AddBuff("Thorns", new BuffData(
            Name: "Thorns",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f));

        mod.AddBuff("Titan", new BuffData(
            Name: "Titan",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f));

        // Inferno potion buff (buff 116, 14400 ticks = 240s).
        mod.AddBuff("Inferno", new BuffData(
            Name: "Inferno",
            Category: BuffCategory.Buff,
            DefaultDuration: 240f));

        // Builder potion buff (buff 107, 162000 ticks = 2700s).
        mod.AddBuff("Builder", new BuffData(
            Name: "Builder",
            Category: BuffCategory.Buff,
            DefaultDuration: 2700f));

        // Weapon Imbue flask buffs (buff 71/73-79, 72000 ticks = 1200s, mutually exclusive group).
        mod.AddBuff("WeaponImbueVenom", new BuffData(
            Name: "Weapon Imbue: Potent Venom",
            Category: BuffCategory.Buff,
            DefaultDuration: 1200f,
            Group: "WeaponImbue"));

        mod.AddBuff("WeaponImbueCursedFlames", new BuffData(
            Name: "Weapon Imbue: Cursed Flames",
            Category: BuffCategory.Buff,
            DefaultDuration: 1200f,
            Group: "WeaponImbue"));

        mod.AddBuff("WeaponImbueFire", new BuffData(
            Name: "Weapon Imbue: Fire",
            Category: BuffCategory.Buff,
            DefaultDuration: 1200f,
            Group: "WeaponImbue"));

        mod.AddBuff("WeaponImbueGold", new BuffData(
            Name: "Weapon Imbue: Gold",
            Category: BuffCategory.Buff,
            DefaultDuration: 1200f,
            Group: "WeaponImbue"));

        mod.AddBuff("WeaponImbueIchor", new BuffData(
            Name: "Weapon Imbue: Ichor",
            Category: BuffCategory.Buff,
            DefaultDuration: 1200f,
            Group: "WeaponImbue"));

        mod.AddBuff("WeaponImbueNanites", new BuffData(
            Name: "Weapon Imbue: Nanites",
            Category: BuffCategory.Buff,
            DefaultDuration: 1200f,
            Group: "WeaponImbue"));

        mod.AddBuff("WeaponImbueConfetti", new BuffData(
            Name: "Weapon Imbue: Confetti",
            Category: BuffCategory.Buff,
            DefaultDuration: 1200f,
            Group: "WeaponImbue"));

        mod.AddBuff("WeaponImbuePoison", new BuffData(
            Name: "Weapon Imbue: Poison",
            Category: BuffCategory.Buff,
            DefaultDuration: 1200f,
            Group: "WeaponImbue"));

        // Thrown potion buffs (buff 119 Lovestruck / buff 120 Stinky, 1800 ticks = 30s).
        mod.AddBuff("Lovestruck", new BuffData(
            Name: "Lovestruck",
            Category: BuffCategory.Debuff,
            DefaultDuration: 30f,
            Cancelable: false));

        mod.AddBuff("Stinky", new BuffData(
            Name: "Stinky",
            Category: BuffCategory.Debuff,
            DefaultDuration: 30f,
            Cancelable: false));

        // Movement potion buffs (buff 15 WaterWalking 36000 ticks=600s; buff 18 Gravitation 10800 ticks=180s).
        mod.AddBuff("WaterWalking", new BuffData(
            Name: "Water Walking",
            Category: BuffCategory.Buff,
            DefaultDuration: 600f));

        mod.AddBuff("Gravitation", new BuffData(
            Name: "Gravitation",
            Category: BuffCategory.Buff,
            DefaultDuration: 180f));

        // Sight potion buffs: Spelunker (9, 300s), Hunter (17, 480s),
        // Dangersense (111, 600s), Biome Sight (343, 300s).
        mod.AddBuff("Spelunker", new BuffData(
            Name: "Spelunker",
            Category: BuffCategory.Buff,
            DefaultDuration: 300f));
        mod.AddBuff("Hunter", new BuffData(
            Name: "Hunter",
            Category: BuffCategory.Buff,
            DefaultDuration: 480f));
        mod.AddBuff("Dangersense", new BuffData(
            Name: "Dangersense",
            Category: BuffCategory.Buff,
            DefaultDuration: 600f));
        mod.AddBuff("BiomeSight", new BuffData(
            Name: "Biome Sight",
            Category: BuffCategory.Buff,
            DefaultDuration: 300f));

        // Food buffs (same group, replace each other)
        mod.AddBuff("WellFed1", new BuffData(
            Name: "Well Fed",
            Category: BuffCategory.Buff,
            DefaultDuration: 600f,
            Effects: new BuffEffect(DefenseBonus: 2, SpeedMultiplier: 0.05f),
            Group: "WellFed"));

        mod.AddBuff("WellFed2", new BuffData(
            Name: "Plenty Satisfied",
            Category: BuffCategory.Buff,
            DefaultDuration: 720f,
            Effects: new BuffEffect(DefenseBonus: 3, SpeedMultiplier: 0.075f),
            Group: "WellFed"));

        // Nebula armor booster buffs (8s, stacks up to level 3; effects are driven by Player lunar armor state).
        foreach (string family in new[] { "NebulaLife", "NebulaMana", "NebulaDamage" })
        {
            for (int level = 1; level <= 3; level++)
            {
                mod.AddBuff($"{family}{level}", new BuffData(
                    Name: $"{family} {level}",
                    Category: BuffCategory.Buff,
                    DefaultDuration: 8f,
                    DowngradeTo: level > 1 ? $"{family}{level - 1}" : null));
            }
        }

        // Stardust armor set bonus buff (vanilla buff 187, icon Buff_187).
        mod.AddBuff("StardustGuardian", new BuffData(
            Name: "Stardust Guardian",
            Category: BuffCategory.Buff,
            DefaultDuration: 60f,
            Cancelable: false));

        // Old One's Army armor set synergies (vanilla buffs 204 Oiled / 205 Ballista Panic).
        mod.AddBuff("Oiled", new BuffData(
            Name: "Oiled",
            Category: BuffCategory.Debuff,
            DefaultDuration: 10f,
            Cancelable: false));

        mod.AddBuff("BallistaPanic", new BuffData(
            Name: "Ballista Panic!",
            Category: BuffCategory.Buff,
            DefaultDuration: 5f,
            Cancelable: false));

        // ScytheWhip / Dark Harvest buff 311 (Harvest Time): +35% whip speed for 3 s.
        mod.AddBuff("ScytheWhip", new BuffData(
            Name: "Harvest Time",
            Category: BuffCategory.Buff,
            DefaultDuration: 3f,
            Cancelable: false));

        // War Table (tile 464) interaction buff 348: +1 max sentry for 108000 ticks (1800 s).
        mod.AddBuff("WarTable", new BuffData(
            Name: "Strategist",
            Category: BuffCategory.Buff,
            DefaultDuration: 1800f,
            Cancelable: false));

        // Vanilla buff 80 Blackout (refreshed for 2 ticks every tick during the Torch God minigame).
        mod.AddBuff("Blackout", new BuffData(
            Name: "Blackout",
            Category: BuffCategory.Debuff,
            DefaultDuration: 2f / 60f,
            Cancelable: false));

        // Debuffs
        mod.AddBuff("Poisoned", new BuffData(
            Name: "Poisoned",
            Category: BuffCategory.Debuff,
            DefaultDuration: 10f,
            Effects: new BuffEffect(DamagePerSec: 2f),
            Cancelable: false));

        mod.AddBuff("OnFire", new BuffData(
            Name: "On Fire!",
            Category: BuffCategory.Debuff,
            DefaultDuration: 5f,
            Effects: new BuffEffect(DamagePerSec: 4f),
            Cancelable: false));

        mod.AddBuff("BrokenArmor", new BuffData(
            Name: "Broken Armor",
            Category: BuffCategory.Debuff,
            DefaultDuration: 10f,
            Effects: new BuffEffect(DefenseBonus: -20),
            Cancelable: false));

        // Red Potion (ItemID 678) normal-world debuffs, 216000 ticks = 3600s (buff IDs 22/23/30/31/33/35/68).
        mod.AddBuff("Darkness", new BuffData(
            Name: "Darkness",
            Category: BuffCategory.Debuff,
            DefaultDuration: 3600f,
            Cancelable: false));
        mod.AddBuff("Cursed", new BuffData(
            Name: "Cursed",
            Category: BuffCategory.Debuff,
            DefaultDuration: 3600f,
            Cancelable: false));
        mod.AddBuff("Bleeding", new BuffData(
            Name: "Bleeding",
            Category: BuffCategory.Debuff,
            DefaultDuration: 3600f,
            Cancelable: false));
        mod.AddBuff("Confused", new BuffData(
            Name: "Confused",
            Category: BuffCategory.Debuff,
            DefaultDuration: 3600f,
            Cancelable: false));
        mod.AddBuff("Weak", new BuffData(
            Name: "Weak",
            Category: BuffCategory.Debuff,
            DefaultDuration: 3600f,
            Cancelable: false));
        mod.AddBuff("Silenced", new BuffData(
            Name: "Silenced",
            Category: BuffCategory.Debuff,
            DefaultDuration: 3600f,
            Cancelable: false));
        mod.AddBuff("Suffocation", new BuffData(
            Name: "Suffocation",
            Category: BuffCategory.Debuff,
            DefaultDuration: 3600f,
            Cancelable: false));

        mod.AddBuff("Slow", new BuffData(
            Name: "Slow",
            Category: BuffCategory.Debuff,
            DefaultDuration: 10f,
            Effects: new BuffEffect(SpeedMultiplier: -0.5f),
            Cancelable: false));

        // Vanilla buff 46 Chilled: movement speed reduced to 75% (strongestMoveSpeedDebuff 0.75).
        // Icy Merman Projectile 177 applies 1500 ticks (25s).
        mod.AddBuff("Chilled", new BuffData(
            Name: "Chilled",
            Category: BuffCategory.Debuff,
            DefaultDuration: 25f,
            Effects: new BuffEffect(SpeedMultiplier: -0.25f),
            Cancelable: false));

        // Deerclops ice spikes apply vanilla Frozen (buff 47) for 20 ticks.
        mod.AddBuff("Frozen", new BuffData(
            Name: "Frozen",
            Category: BuffCategory.Debuff,
            DefaultDuration: 1f / 3f,
            Effects: new BuffEffect(SpeedMultiplier: -1f),
            Cancelable: false));

        // Vanilla buff 44 Frostburn: lifeRegen -16 (0.5 HP/s per unit => 8 HP/s).
        // Ice Elemental Projectile 128 applies 360 ticks (6s) at 1/3 chance.
        mod.AddBuff("Frostburn", new BuffData(
            Name: "Frostburn",
            Category: BuffCategory.Debuff,
            DefaultDuration: 6f,
            Effects: new BuffEffect(DamagePerSec: 8f),
            Cancelable: false));

        // Vanilla buff 69 Ichor: statDefense -15. Ichor Sticker Projectile 288 applies 900 ticks (15s).
        mod.AddBuff("Ichor", new BuffData(
            Name: "Ichor",
            Category: BuffCategory.Debuff,
            DefaultDuration: 15f,
            Effects: new BuffEffect(DefenseBonus: -15),
            Cancelable: false));

        mod.AddBuff("PotionSickness", new BuffData(
            Name: "Potion Sickness",
            Category: BuffCategory.Debuff,
            DefaultDuration: 60f,
            Cancelable: false));

        // Vanilla buff 94 Mana Sickness: 300 ticks (5s); magic damage scales down by up to 25%.
        mod.AddBuff("ManaSickness", new BuffData(
            Name: "Mana Sickness",
            Category: BuffCategory.Debuff,
            DefaultDuration: 5f,
            Cancelable: false));

        // Moon Lord's Moon Leech Clot debuff (vanilla buff 145, 840 ticks Classic / 960 Expert).
        mod.AddBuff("MoonBite", new BuffData(
            Name: "Moon Bite",
            Category: BuffCategory.Debuff,
            DefaultDuration: 14f,
            Cancelable: false));
    }
}
