using Terraria3D.items;

namespace Terraria3D.content.vanilla.items;

/// <summary>Progression boss summons, drops, lunar gear, treasure bags, relics and pets.</summary>
internal static class VanillaBossItems
{
    public static void Register(TerrariaMod mod)
    {
        // COM-01 boss summon items, drops, treasure bags, relics and master pets.
        foreach (string summonId in new[]
        {
            "BloodySpine", "Abeemination", "MechanicalEye", "MechanicalWorm", "MechanicalSkull",
            "PlanterasBulb", "LihzahrdPowerCell", "TruffleWorm", "QueenSlimeCrystal", "DeerThing",
        })
        {
            mod.AddItem(summonId, new ItemType(summonId, ItemCategory.Consumable, 20, IsConsumable: true));
        }
        // Eternia Crystal (Old One's Army start item; used directly in this 3D adaptation).
        mod.AddItem("DD2ElderCrystal", new ItemType("DD2ElderCrystal", ItemCategory.Consumable, 999, IsConsumable: true));
        // Prismatic Lacewing (Empress of Light summon): captured critter stack size 999.
        mod.AddItem("EmpressButterfly", new ItemType("EmpressButterfly", ItemCategory.Consumable, 999, IsConsumable: true));
        mod.AddItem("GelBalloon", new ItemType("GelBalloon", ItemCategory.Consumable, 999, IsConsumable: true));
        foreach (string materialId in new[]
        {
            "CrimtaneOre", "DemoniteOre", "ShadowScale", "TissueSample", "HallowedBar",
            "SoulofFright", "SoulofMight", "SoulofSight", "BeeWax", "TempleKey",
            "StyngerBolt", "BeetleHusk", "MechanicalWheelPiece", "MechanicalWagonPiece",
            "MechanicalBatteryPiece", "UnholyArrow", "Solidifier", "FallenStar",
            "BrainMask", "BeeMask", "TwinMask", "DestroyerMask", "SkeletronPrimeMask", "PlanteraMask",
            "GolemMask", "BossMaskCultist", "EyeMask", "EaterMask", "SkeletronMask", "FleshMask",
            "KingSlimeMask", "BossMaskMoonlord", "DukeFishronMask", "DukeFishronTrophy",
            "FairyQueenMask", "FairyQueenTrophy", "QueenSlimeMask", "QueenSlimeTrophy",
            "DeerclopsMask", "DeerclopsTrophy", "ChesterPetItem",
            "BossMaskBetsy", "BossTrophyBetsy", "DefenderMedal",
            "KingSlimeTrophy", "EyeofCthulhuTrophy", "EaterofWorldsTrophy", "BrainofCthulhuTrophy",
            "QueenBeeTrophy", "SkeletronTrophy", "WallofFleshTrophy", "DestroyerTrophy",
            "RetinazerTrophy", "SpazmatismTrophy", "SkeletronPrimeTrophy", "PlanteraTrophy",
            "GolemTrophy", "AncientCultistTrophy", "MoonLordTrophy",
            "Lens", "RottenChunk", "Vertebrae", "VileMushroom", "ViciousMushroom", "VilePowder",
            "ViciousPowder", "Stinger", "Hive", "Bottle", "Glass", "Ruby",
            "GoldCrown", "PlatinumCrown", "SoulofLight", "SoulofNight", "Bone",
            "CorruptSeeds", "CrimsonSeeds", "FragmentVortex", "FragmentNebula", "FragmentSolar",
            "FragmentStardust", "CobaltBar", "PalladiumBar", "MythrilBar", "OrichalcumBar",
            "AdamantiteBar", "TitaniumBar", "LunarOre", "LunarBar",
        })
        {
            var category = materialId == "UnholyArrow" ? ItemCategory.Ammo : ItemCategory.Material;
            mod.AddItem(materialId, new ItemType(materialId, category, materialId == "UnholyArrow" ? 999 : 999));
        }
        mod.AddItem("RocketI", new ItemType("Rocket I", ItemCategory.Ammo, 999, Damage: 40,
            Tooltip: "Small blast radius rocket ammunition for launchers"));
        foreach (string armorId in new[] { "BeeHat", "BeeShirt", "BeePants" })
            mod.AddItem(armorId, new ItemType(armorId, ItemCategory.Armor, 1, Defense: 0));
        mod.AddItem("CrystalNinjaHelmet", new ItemType("CrystalNinjaHelmet", ItemCategory.Armor, 1, Defense: 12,
            RangedCritBonus: 5, MagicCritBonus: 5, ManaCostReduction: 0.10f));
        mod.AddItem("CrystalNinjaChestplate", new ItemType("CrystalNinjaChestplate", ItemCategory.Armor, 1, Defense: 14,
            DamageBonus: 0.05f, AmmoSaveChance: 0.10f));
        mod.AddItem("CrystalNinjaLeggings", new ItemType("CrystalNinjaLeggings", ItemCategory.Armor, 1, Defense: 10,
            SpeedBonus: 0.20f));
        mod.AddItem("Eyebrella", new ItemType("Eyebrella", ItemCategory.Armor, 1, Defense: 0));
        // Vanilla ItemID 5113 Radio Thing is a placeable 3x3 monolith (TileID 733), not an accessory.
        mod.AddItem("DontStarveShaderItem", new ItemType("DontStarveShaderItem", ItemCategory.Block, 999));
        mod.AddItem("DizzyHat", new ItemType("DizzyHat", ItemCategory.Armor, 1, Defense: 0));
        foreach (string accessoryId in new[]
        {
            "WormScarf", "BrainOfConfusion", "HiveBackpack", "BoneGlove", "DemonHeart", "SporeSac",
            "ShinyStone", "HoneyComb", "HoneyedGoggles", "QueenOfBees", "SunStone", "EyeoftheGolem",
            "ThornHook", "Seedling", "EatersBone", "Binoculars", "SkeletronHand", "BookofSkulls",
            "SlimeHook", "SorcererEmblem", "WarriorEmblem", "RangerEmblem", "SummonerEmblem",
            "GravityGlobe", "SuspiciousLookingTentacle", "LongRainbowTrailWings", "MeowmereMinecart",
            "FishronWings", "ShrimpyTruffle",
            "RainbowWings", "EmpressFlightBooster", "RainbowCursor",
            "QueenSlimeMountSaddle", "QueenSlimeHook", "VolatileGelatin",
            "BoneHelm", "BetsyWings",
        })
        {
            mod.AddItem(accessoryId, new ItemType(accessoryId, ItemCategory.Accessory, 1));
        }
        mod.AddItem("Nectar", new ItemType("Nectar", ItemCategory.Consumable, 30, IsConsumable: true, HealthBonus: 0));
        mod.AddItem("HallowBossDye", new ItemType("HallowBossDye", ItemCategory.Consumable, 99, IsConsumable: true));
        mod.AddItem("BottledHoney", new ItemType("Bottled Honey", ItemCategory.Consumable, 30, IsConsumable: true, HealthBonus: 20, Tooltip: "Restores 20 life"));
        mod.AddItem("LunarCraftingStation", new ItemType("Lunar Crafting Station", ItemCategory.Block, 99));
        mod.AddItem("MythrilAnvil", new ItemType("Mythril Anvil", ItemCategory.Block, 99));
        mod.AddItem("OrichalcumAnvil", new ItemType("Orichalcum Anvil", ItemCategory.Block, 99));
        mod.AddItem("AdamantiteForge", new ItemType("Adamantite Forge", ItemCategory.Block, 99));
        mod.AddItem("TitaniumForge", new ItemType("Titanium Forge", ItemCategory.Block, 99));
        foreach (var (pickId, pickDamage) in new[]
        {
            ("CobaltPickaxe", 10), ("PalladiumPickaxe", 12), ("MythrilPickaxe", 15),
            ("OrichalcumPickaxe", 17), ("AdamantitePickaxe", 20), ("TitaniumPickaxe", 27),
        })
            mod.AddItem(pickId, new ItemType(pickId, ItemCategory.Tool, 1, Damage: pickDamage));
        mod.AddItem("Beeenade", new ItemType("Beenade", ItemCategory.Consumable, 999, IsConsumable: true));
        foreach (var (weaponId, damage) in new[]
        {
            ("BeeGun", 21), ("BeeKeeper", 26), ("BeesKnees", 23), ("BoneRattle", 11),
            ("HiveWand", 15), ("PygmyStaff", 27), ("GrenadeLauncher", 50), ("VenusMagnum", 38),
            ("NettleBurst", 35), ("LeafBlower", 31), ("FlowerPow", 65), ("WaspGun", 31),
            ("Seedler", 50), ("FlowerWhip", 15), ("Stynger", 45), ("PossessedHatchet", 80),
            ("HeatRay", 36), ("StaffofEarth", 45), ("GolemFist", 76), ("TheAxe", 80), ("SlimeGun", 23),
            ("BreakerBlade", 70), ("ClockworkAssaultRifle", 17), ("LaserRifle", 29), ("FireWhip", 36),
            ("Terrarian", 190), ("StarWrath", 170), ("SDMG", 85), ("Celeb2", 50),
            ("LastPrism", 100), ("LunarFlareBook", 100), ("RainbowCrystalStaff", 130),
            ("MoonlordTurretStaff", 100), ("MoonLordWhip", 110), ("PortalGun", 0),
            ("FlaironFlail", 66), ("Tsunami", 53), ("RazorbladeTyphoon", 85), ("TempestStaff", 50),
            ("EelWhip", 150), ("Kraken", 120), ("BubbleGun", 70),
            ("PiercingStarlight", 80), ("FairyQueenMagicItem", 50), ("FairyQueenRangedItem", 50),
            ("RainbowWhip", 170), ("SparkleGuitar", 85), ("EmpressBlade", 90), ("Smolstar", 6),
            ("PewMaticHorn", 20), ("WeatherPain", 13), ("HoundiusShootius", 24),
            ("DD2SquireBetsySword", 180), ("ApprenticeStaffT3", 100), ("MonkStaffT3", 140),
        })
        {
            bool tool = weaponId == "TheAxe";
            mod.AddItem(weaponId, new ItemType(weaponId, tool ? ItemCategory.Tool : ItemCategory.Weapon,
                tool ? 1 : (weaponId == "Seedler" || weaponId == "FlowerWhip" ? 1 : 1), Damage: damage));
        }
        mod.AddItem("LucyTheAxe", new ItemType("LucyTheAxe", ItemCategory.Tool, 1, Damage: 27,
            CritBonus: 10));
        mod.AddItem("DD2BetsyBow", new ItemType("DD2BetsyBow", ItemCategory.Weapon, 1,
            Damage: 38, CritBonus: 3));
        // Blood Moon fishing enemy drops (ItemDropDatabase.RegisterBloodMoonFishing).
        mod.AddItem("ChumBucket", new ItemType("ChumBucket", ItemCategory.Consumable, 999));
        mod.AddItem("VampireFrogStaff", new ItemType("VampireFrogStaff", ItemCategory.Weapon, 1, Damage: 11));
        mod.AddItem("BloodRainBow", new ItemType("BloodRainBow", ItemCategory.Weapon, 1, Damage: 14));
        mod.AddItem("BloodFishingRod", new ItemType("BloodFishingRod", ItemCategory.Tool, 1));
        mod.AddItem("MoneyTrough", new ItemType("MoneyTrough", ItemCategory.Consumable, 1));
        mod.AddItem("SharpTears", new ItemType("SharpTears", ItemCategory.Weapon, 1, Damage: 40));
        mod.AddItem("BloodHamaxe", new ItemType("BloodHamaxe", ItemCategory.Tool, 1, Damage: 30));
        mod.AddItem("DripplerFlail", new ItemType("DripplerFlail", ItemCategory.Weapon, 1, Damage: 55));
        mod.AddItem("SanguineStaff", new ItemType("SanguineStaff", ItemCategory.Weapon, 1, Damage: 35));
        mod.AddItem("BloodMoonMonolith", new ItemType("BloodMoonMonolith", ItemCategory.Block, 999));
        mod.AddItem("BloodMoonStarter", new ItemType("BloodMoonStarter", ItemCategory.Consumable, 20));
        foreach (string bagId in new[]
        {
            "KingSlimeBossBag", "EyeOfCthulhuBossBag", "EaterOfWorldsBossBag", "BrainOfCthulhuBossBag",
            "QueenBeeBossBag", "SkeletronBossBag", "WallOfFleshBossBag", "DestroyerBossBag",
            "TwinsBossBag", "SkeletronPrimeBossBag", "PlanteraBossBag", "GolemBossBag",
            "CultistBossBag", "MoonLordBossBag", "FishronBossBag", "FairyQueenBossBag", "QueenSlimeBossBag",
            "DeerclopsBossBag", "BossBagBetsy",
        })
        {
            mod.AddItem(bagId, new ItemType(bagId, ItemCategory.Consumable, 20, IsConsumable: true));
        }
        foreach (string relicOrPet in new[]
        {
            "KingSlimeMasterTrophy", "EyeofCthulhuMasterTrophy", "EaterofWorldsMasterTrophy",
            "BrainofCthulhuMasterTrophy", "QueenBeeMasterTrophy", "SkeletronMasterTrophy",
            "WallofFleshMasterTrophy", "TwinsMasterTrophy", "DestroyerMasterTrophy",
            "SkeletronPrimeMasterTrophy", "PlanteraMasterTrophy", "GolemMasterTrophy",
            "LunaticCultistMasterTrophy", "MoonLordMasterTrophy",
            "KingSlimePetItem", "EyeOfCthulhuPetItem", "EaterOfWorldsPetItem", "BrainOfCthulhuPetItem",
            "QueenBeePetItem", "SkeletronPetItem", "WallOfFleshGoatMountItem", "TwinsPetItem",
            "DestroyerPetItem", "SkeletronPrimePetItem", "PlanteraPetItem", "GolemPetItem",
            "LunaticCultistPetItem", "MoonLordPetItem", "DukeFishronMasterTrophy", "DukeFishronPetItem",
            "FairyQueenMasterTrophy", "FairyQueenPetItem", "QueenSlimeMasterTrophy", "QueenSlimePetItem",
            "DeerclopsMasterTrophy", "DeerclopsPetItem",
            "BetsyMasterTrophy", "DD2BetsyPetItem",
        })
        {
            mod.AddItem(relicOrPet, new ItemType(relicOrPet, ItemCategory.Material, 1));
        }
    }
}
