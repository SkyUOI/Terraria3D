extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"BlueWrench": 850,
	"GreenWrench": 851,
	"MarshmallowonaStick": 968,
	"LifeFruit": 1291,
	"SpectrePaintbrush": 1543,
	"SpectrePaintRoller": 1544,
	"SpectrePaintScraper": 1545,
	"BugNet": 1991,
	"Minecart": 2343,
	"BottomlessBucket": 3031,
	"SuperAbsorbantSponge": 3032,
	"MagicWaterDropper": 3182,
	"MagicLavaDropper": 3184,
	"MagicHoneyDropper": 3185,
	"EmptyDropper": 3186,
	"BrownString": 3305,
	"RainbowString": 3307,
	"WireKite": 3611,
	"YellowWrench": 3612,
	"MulticolorWrench": 3625,
	"LogicSensor_Water": 3726,
	"LogicSensor_Lava": 3727,
	"LogicSensor_Honey": 3728,
	"LogicSensor_Liquid": 3729,
	"SillyBalloonTiedPink": 3743,
	"SillyBalloonTiedPurple": 3744,
	"SillyBalloonTiedGreen": 3745,
	"PartyBundleOfBalloonTile": 3748,
	"MagicSandDropper": 3782,
	"GolfBall": 3989,
	"MaidHead": 4128,
	"MaidShirt": 4129,
	"MaidPants": 4130,
	"VoidLens": 4131,
	"GolfBallDyedBlack": 4242,
	"GolfBallDyedBlue": 4243,
	"GolfBallDyedBrown": 4244,
	"GolfBallDyedCyan": 4245,
	"GolfBallDyedGreen": 4246,
	"GolfBallDyedLimeGreen": 4247,
	"GolfBallDyedOrange": 4248,
	"GolfBallDyedPink": 4249,
	"GolfBallDyedPurple": 4250,
	"GolfBallDyedRed": 4251,
	"GolfBallDyedSkyBlue": 4252,
	"GolfBallDyedTeal": 4253,
	"GolfBallDyedViolet": 4254,
	"GolfBallDyedYellow": 4255,
	"MagicConch": 4263,
	"GoldGoldfish": 4274,
	"GoldGoldfishBowl": 4275,
	"LavaMoss": 4354,
	"Pupfish": 4373,
	"KryptonMoss": 4377,
	"XenonMoss": 4378,
	"ArgonMoss": 4389,
	"PupfishBowl": 4398,
	"WhitePearl": 4412,
	"BlackPearl": 4413,
	"AmethystMinecart": 4451,
	"TopazMinecart": 4452,
	"SapphireMinecart": 4453,
	"EmeraldMinecart": 4454,
	"RubyMinecart": 4455,
	"DiamondMinecart": 4456,
	"AmberMinecart": 4467,
	"BeetleMinecart": 4468,
	"LuckPotionLesser": 4477,
	"LuckPotion": 4478,
	"LuckPotionGreater": 4479,
	"SuperHeroCostume": 4653,
	"SuperHeroTights": 4654,
	"CoffinMinecart": 4745,
	"DontHurtCrittersBook": 4767,
	"FireproofBugNet": 4821,
	"PotionOfReturn": 4870,
	"WilsonBeardShort": 5104,
	"WilsonBeardLong": 5105,
	"WilsonBeardMagnificent": 5106,
	"FartMinecart": 5125,
	"VioletMoss": 5127,
	"RainbowMoss": 5128,
	"Flymeal": 5129,
	"ResplendentDessert": 5131,
	"StinkbugHousingBlocker": 5137,
	"StinkbugHousingBlockerEcho": 5138,
	"FishingBobber": 5139,
	"FishingBobberGlowingStar": 5140,
	"FishingBobberGlowingLava": 5141,
	"FishingBobberGlowingKrypton": 5142,
	"FishingBobberGlowingXenon": 5143,
	"FishingBobberGlowingArgon": 5144,
	"FishingBobberGlowingViolet": 5145,
	"FishingBobberGlowingRainbow": 5146,
	"TerraFartMinecart": 5288,
	"HoneyAbsorbantSponge": 5303,
	"UltraAbsorbantSponge": 5304,
	"DontHurtNatureBook": 5309,
	"DontHurtComboBook": 5323,
	"MechdusaSummon": 5334,
	"BottomlessShimmerBucket": 5364,
	"ShellphoneDummy": 5437,
	"Fertilizer": 5438,
	"DeadCellsBeheadedHead": 5457,
	"LifeFruitHealingPotion": 5496,
	"PufferfishPet": 5513,
	"ChippysWings": 5627,
	"ScryingOrb": 5644,
	"HeroicisWings": 5659,
	"HeroicisWingsInactive": 5661,
	"PalworldMinionCattiva": 5663,
	"PalworldMinionFoxsparks": 5664,
	"PalworldPetChillet": 5665,
	"PalworldPetChilletIgnis": 5666,
	"PalworldDigtoise": 5667,
	"ChippysWingsInactive": 5737,
	"DamagingSpikeBlock": 6134,
	"PalworldMinionTrustyCattiva": 6148,
	"PalworldMinionTrustyFoxsparks": 6149,
	"PalworldMountTrustyChillet": 6150,
	"PalworldMountTrustyChilletIgnis": 6151,
	"PalworldTrustyDigtoise": 6174,
	"OldStyleParkourBook": 6190,
	"PalworldLittleKinshipPeach": 6191,
	"PalworldKinshipPeach": 6192,
}

const RECIPES := [
	{"result": "MarshmallowonaStick", "amount": 1, "ingredients": [["Marshmallow", 1], ["Wood", 1]]},
	{"result": "SpectrePaintbrush", "amount": 1, "ingredients": [["SpectreBar", 8]]},
	{"result": "SpectrePaintRoller", "amount": 1, "ingredients": [["SpectreBar", 8]]},
	{"result": "SpectrePaintScraper", "amount": 1, "ingredients": [["SpectreBar", 8]]},
	{"result": "Minecart", "amount": 1, "ingredients": [["IronBar", 15], ["Wood", 10]]},
	{"result": "MagicWaterDropper", "amount": 1, "ingredients": [["EmptyDropper", 1]]},
	{"result": "MagicLavaDropper", "amount": 1, "ingredients": [["EmptyDropper", 1]]},
	{"result": "MagicHoneyDropper", "amount": 1, "ingredients": [["EmptyDropper", 1]]},
	{"result": "BrownString", "amount": 1, "ingredients": [["WhiteString", 1], ["BrownDye", 1]]},
	{"result": "RainbowString", "amount": 1, "ingredients": [["WhiteString", 1], ["RainbowDye", 1]]},
	{"result": "WireKite", "amount": 1, "ingredients": [["MulticolorWrench", 1], ["MechanicalLens", 1], ["LaserRuler", 1], ["Wire", 60]]},
	{"result": "MulticolorWrench", "amount": 1, "ingredients": [["Wrench", 1], ["GreenWrench", 1], ["BlueWrench", 1], ["YellowWrench", 1], ["WireCutter", 1]]},
	{"result": "LogicSensor_Water", "amount": 1, "ingredients": [["Cog", 5], ["MagicWaterDropper", 1], ["Wire", 1]]},
	{"result": "LogicSensor_Lava", "amount": 1, "ingredients": [["Cog", 5], ["MagicLavaDropper", 1], ["Wire", 1]]},
	{"result": "LogicSensor_Honey", "amount": 1, "ingredients": [["Cog", 5], ["MagicHoneyDropper", 1], ["Wire", 1]]},
	{"result": "LogicSensor_Liquid", "amount": 1, "ingredients": [["Cog", 5], ["MagicWaterDropper", 1], ["MagicLavaDropper", 1], ["MagicHoneyDropper", 1], ["Wire", 1]]},
	{"result": "PartyBundleOfBalloonTile", "amount": 1, "ingredients": [["SillyBalloonTiedPink", 1], ["SillyBalloonTiedPurple", 1], ["SillyBalloonTiedGreen", 1]]},
	{"result": "MagicSandDropper", "amount": 3, "ingredients": [["EmptyDropper", 3], ["SandBlock", 1]]},
	{"result": "MaidHead", "amount": 1, "ingredients": [["Silk", 20], ["BlackThread", 3]]},
	{"result": "MaidShirt", "amount": 1, "ingredients": [["Silk", 20], ["BlackThread", 3]]},
	{"result": "MaidPants", "amount": 1, "ingredients": [["Silk", 20], ["BlackThread", 3]]},
	{"result": "VoidLens", "amount": 1, "ingredients": [["Bone", 30], ["JungleSpores", 15], ["ShadowScale", 30]]},
	{"result": "GolfBallDyedBlack", "amount": 1, "ingredients": [["GolfBall", 1], ["BlackDye", 1]]},
	{"result": "GolfBallDyedBlue", "amount": 1, "ingredients": [["GolfBall", 1], ["BlueDye", 1]]},
	{"result": "GolfBallDyedBrown", "amount": 1, "ingredients": [["GolfBall", 1], ["BrownDye", 1]]},
	{"result": "GolfBallDyedCyan", "amount": 1, "ingredients": [["GolfBall", 1], ["CyanDye", 1]]},
	{"result": "GolfBallDyedGreen", "amount": 1, "ingredients": [["GolfBall", 1], ["GreenDye", 1]]},
	{"result": "GolfBallDyedLimeGreen", "amount": 1, "ingredients": [["GolfBall", 1], ["LimeDye", 1]]},
	{"result": "GolfBallDyedOrange", "amount": 1, "ingredients": [["GolfBall", 1], ["OrangeDye", 1]]},
	{"result": "GolfBallDyedPink", "amount": 1, "ingredients": [["GolfBall", 1], ["PinkDye", 1]]},
	{"result": "GolfBallDyedPurple", "amount": 1, "ingredients": [["GolfBall", 1], ["PurpleDye", 1]]},
	{"result": "GolfBallDyedRed", "amount": 1, "ingredients": [["GolfBall", 1], ["RedDye", 1]]},
	{"result": "GolfBallDyedSkyBlue", "amount": 1, "ingredients": [["GolfBall", 1], ["SkyBlueDye", 1]]},
	{"result": "GolfBallDyedTeal", "amount": 1, "ingredients": [["GolfBall", 1], ["TealDye", 1]]},
	{"result": "GolfBallDyedViolet", "amount": 1, "ingredients": [["GolfBall", 1], ["VioletDye", 1]]},
	{"result": "GolfBallDyedYellow", "amount": 1, "ingredients": [["GolfBall", 1], ["YellowDye", 1]]},
	{"result": "GoldGoldfishBowl", "amount": 1, "ingredients": [["GoldGoldfish", 1], ["BottledWater", 1]]},
	{"result": "PupfishBowl", "amount": 1, "ingredients": [["Pupfish", 1], ["BottledWater", 1]]},
	{"result": "AmethystMinecart", "amount": 1, "ingredients": [["Minecart", 1], ["LargeAmethyst", 1]]},
	{"result": "TopazMinecart", "amount": 1, "ingredients": [["Minecart", 1], ["LargeTopaz", 1]]},
	{"result": "SapphireMinecart", "amount": 1, "ingredients": [["Minecart", 1], ["LargeSapphire", 1]]},
	{"result": "EmeraldMinecart", "amount": 1, "ingredients": [["Minecart", 1], ["LargeEmerald", 1]]},
	{"result": "RubyMinecart", "amount": 1, "ingredients": [["Minecart", 1], ["LargeRuby", 1]]},
	{"result": "DiamondMinecart", "amount": 1, "ingredients": [["Minecart", 1], ["LargeDiamond", 1]]},
	{"result": "AmberMinecart", "amount": 1, "ingredients": [["Minecart", 1], ["LargeAmber", 1]]},
	{"result": "BeetleMinecart", "amount": 1, "ingredients": [["Minecart", 1], ["BeetleHusk", 8]]},
	{"result": "LuckPotionLesser", "amount": 1, "ingredients": [["BottledWater", 1], ["Waterleaf", 1], ["LadyBug", 1], ["WhitePearl", 1]]},
	{"result": "LuckPotion", "amount": 1, "ingredients": [["BottledWater", 1], ["Waterleaf", 1], ["LadyBug", 1], ["BlackPearl", 1]]},
	{"result": "LuckPotionGreater", "amount": 1, "ingredients": [["BottledWater", 1], ["Waterleaf", 1], ["LadyBug", 1], ["PinkPearl", 1]]},
	{"result": "SuperHeroCostume", "amount": 1, "ingredients": [["Silk", 20], ["GreenThread", 3]]},
	{"result": "SuperHeroTights", "amount": 1, "ingredients": [["Silk", 20], ["GreenThread", 3]]},
	{"result": "CoffinMinecart", "amount": 1, "ingredients": [["IronBar", 5], ["Wood", 10], ["RottenChunk", 10]]},
	{"result": "FireproofBugNet", "amount": 1, "ingredients": [["HellstoneBar", 15], ["BugNet", 1]]},
	{"result": "PotionOfReturn", "amount": 1, "ingredients": [["RecallPotion", 1], ["Obsidifish", 1]]},
	{"result": "WilsonBeardShort", "amount": 1, "ingredients": [["WilsonBeardLong", 1]]},
	{"result": "WilsonBeardLong", "amount": 1, "ingredients": [["WilsonBeardMagnificent", 1]]},
	{"result": "FartMinecart", "amount": 1, "ingredients": [["Minecart", 1], ["WhoopieCushion", 1]]},
	{"result": "Flymeal", "amount": 1, "ingredients": [["PlatinumBroadsword", 1], ["Stinkbug", 5]]},
	{"result": "ResplendentDessert", "amount": 1, "ingredients": [["KingSlimePetItem", 1], ["QueenSlimePetItem", 1]]},
	{"result": "StinkbugHousingBlocker", "amount": 1, "ingredients": [["Stinkbug", 1]]},
	{"result": "StinkbugHousingBlockerEcho", "amount": 1, "ingredients": [["Stinkbug", 1]]},
	{"result": "FishingBobberGlowingStar", "amount": 1, "ingredients": [["FishingBobber", 1], ["FallenStar", 5]]},
	{"result": "FishingBobberGlowingLava", "amount": 1, "ingredients": [["FishingBobberGlowingStar", 1], ["LavaMoss", 5]]},
	{"result": "FishingBobberGlowingKrypton", "amount": 1, "ingredients": [["FishingBobberGlowingStar", 1], ["KryptonMoss", 5]]},
	{"result": "FishingBobberGlowingXenon", "amount": 1, "ingredients": [["FishingBobberGlowingStar", 1], ["XenonMoss", 5]]},
	{"result": "FishingBobberGlowingArgon", "amount": 1, "ingredients": [["FishingBobberGlowingStar", 1], ["ArgonMoss", 5]]},
	{"result": "FishingBobberGlowingViolet", "amount": 1, "ingredients": [["FishingBobberGlowingStar", 1], ["VioletMoss", 5]]},
	{"result": "FishingBobberGlowingRainbow", "amount": 1, "ingredients": [["FishingBobberGlowingStar", 1], ["RainbowMoss", 5]]},
	{"result": "TerraFartMinecart", "amount": 1, "ingredients": [["FartMinecart", 1], ["TerraToilet", 1]]},
	{"result": "UltraAbsorbantSponge", "amount": 1, "ingredients": [["SuperAbsorbantSponge", 1], ["LavaAbsorbantSponge", 1], ["HoneyAbsorbantSponge", 1]]},
	{"result": "DontHurtComboBook", "amount": 1, "ingredients": [["DontHurtCrittersBook", 1], ["DontHurtNatureBook", 1]]},
	{"result": "MechdusaSummon", "amount": 1, "ingredients": [["MechanicalEye", 1], ["MechanicalSkull", 1], ["MechanicalWorm", 1]]},
	{"result": "BottomlessShimmerBucket", "amount": 1, "ingredients": [["LunarBar", 10], ["BottomlessBucket", 1]]},
	{"result": "ShellphoneDummy", "amount": 1, "ingredients": [["CellPhone", 1], ["MagicConch", 1], ["DemonConch", 1]]},
	{"result": "Fertilizer", "amount": 1, "ingredients": [["PoopBlock", 3], ["Bone", 3], ["AshBlock", 3]]},
	{"result": "DeadCellsBeheadedHead", "amount": 1, "ingredients": [["SoulofNight", 10], ["ShadowCandle", 1], ["RottenChunk", 10]]},
	{"result": "LifeFruitHealingPotion", "amount": 3, "ingredients": [["GreaterHealingPotion", 3], ["LifeFruit", 1]]},
	{"result": "PufferfishPet", "amount": 1, "ingredients": [["Pufferfish", 5], ["Shrimp", 10]]},
	{"result": "ChippysWings", "amount": 1, "ingredients": [["ChippysWingsInactive", 1], ["SoulofFlight", 20], ["HallowedBar", 12]]},
	{"result": "ScryingOrb", "amount": 1, "ingredients": [["MagicMirror", 1], ["Lens", 2], ["WormholePotion", 4]]},
	{"result": "HeroicisWings", "amount": 1, "ingredients": [["HeroicisWingsInactive", 1], ["SoulofFlight", 20], ["HallowedBar", 12]]},
	{"result": "DamagingSpikeBlock", "amount": 1, "ingredients": [["SpikeBlock", 1]]},
	{"result": "PalworldMinionTrustyCattiva", "amount": 1, "ingredients": [["PalworldMinionCattiva", 1], ["PalworldKinshipPeach", 1]]},
	{"result": "PalworldMinionTrustyFoxsparks", "amount": 1, "ingredients": [["PalworldMinionFoxsparks", 1], ["PalworldKinshipPeach", 1]]},
	{"result": "PalworldMountTrustyChillet", "amount": 1, "ingredients": [["PalworldPetChillet", 1], ["PalworldLittleKinshipPeach", 1]]},
	{"result": "PalworldMountTrustyChilletIgnis", "amount": 1, "ingredients": [["PalworldPetChilletIgnis", 1], ["PalworldLittleKinshipPeach", 1]]},
	{"result": "PalworldTrustyDigtoise", "amount": 1, "ingredients": [["PalworldDigtoise", 1], ["PalworldLittleKinshipPeach", 1]]},
	{"result": "OldStyleParkourBook", "amount": 1, "ingredients": [["Book", 1], ["LunarBar", 10]]},
	{"result": "PalworldLittleKinshipPeach", "amount": 1, "ingredients": [["Peach", 1], ["SoulofLight", 12], ["SoulofNight", 12]]},
	{"result": "PalworldKinshipPeach", "amount": 1, "ingredients": [["LifeFruit", 1], ["SoulofLight", 12], ["SoulofNight", 12]]},
]


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func test_remaining_main_recipe_items_items_and_recipes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for item_id in ITEMS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ITEMS[item_id]))).override_failure_message(
			"Missing icon for " + str(item_id)).is_true()
		var name_key := "Items.ItemName." + str(item_id)
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
			"Missing vanilla item name for " + str(item_id)).is_true()
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var expected_amount := int(recipe["amount"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).override_failure_message(
			result_id + " result count").is_equal(expected_amount)
		for entry in ingredients:
			assert_int(int(player.CountInventoryItem(str(entry[0])))).override_failure_message(
				result_id + " should consume " + str(entry[0])).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ingredients.size()):
			var entry = ingredients[idx]
			var qty := int(entry[1]) - (1 if idx == ingredients.size() - 1 else 0)
			if qty > 0: player.GiveItem(str(entry[0]), qty)
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	await Helper.dispose_world(self, world)
