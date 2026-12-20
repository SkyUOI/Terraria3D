extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"HayWall": 1728,
	"ChlorophyteBrickWall": 2789,
	"CrimtaneBrickWall": 2790,
	"ShroomitePlatingWall": 2791,
	"DesertFossil": 3347,
	"DesertFossilWall": 3348,
	"SillyBalloonPink": 3736,
	"SillyBalloonPurple": 3737,
	"SillyBalloonPinkWall": 3760,
	"SillyBalloonPurpleWall": 3761,
	"SillyBalloonGreenWall": 3762,
	"CrimstoneBrickWall": 4052,
	"SmoothSandstoneWall": 4053,
	"GoldStarryGlassWall": 4279,
	"BlueStarryGlassWall": 4280,
	"EchoBlock": 4392,
	"LargeBambooBlock": 4547,
	"LargeBambooBlockWall": 4548,
	"BambooBlockWall": 4565,
	"EchoWall": 5291,
	"ReefWall": 5307,
	"PoopBlock": 5395,
	"PoopWall": 5396,
	"ShimmerBrickWall": 5399,
	"LunarRustBrick": 5401,
	"DarkCelestialBrick": 5402,
	"AstraBrick": 5403,
	"CosmicEmberBrick": 5404,
	"CryocoreBrick": 5405,
	"MercuryBrick": 5406,
	"StarRoyaleBrick": 5407,
	"HeavenforgeBrick": 5408,
	"LunarRustBrickWall": 5409,
	"DarkCelestialBrickWall": 5410,
	"AstraBrickWall": 5411,
	"CosmicEmberBrickWall": 5412,
	"CryocoreBrickWall": 5413,
	"MercuryBrickWall": 5414,
	"StarRoyaleBrickWall": 5415,
	"HeavenforgeBrickWall": 5416,
	"AncientBlueDungeonBrick": 5417,
	"AncientBlueDungeonBrickWall": 5418,
	"AncientGreenDungeonBrick": 5419,
	"AncientGreenDungeonBrickWall": 5420,
	"AncientPinkDungeonBrick": 5421,
	"AncientPinkDungeonBrickWall": 5422,
	"AncientGoldBrick": 5423,
	"AncientGoldBrickWall": 5424,
	"AncientSilverBrick": 5425,
	"AncientSilverBrickWall": 5426,
	"AncientCopperBrick": 5427,
	"AncientCopperBrickWall": 5428,
	"AncientCobaltBrick": 5429,
	"AncientCobaltBrickWall": 5430,
	"AncientMythrilBrick": 5431,
	"AncientMythrilBrickWall": 5432,
	"AncientObsidianBrick": 5433,
	"AncientObsidianBrickWall": 5434,
	"AncientHellstoneBrick": 5435,
	"AncientHellstoneBrickWall": 5436,
	"LavaMossBlock": 5439,
	"ArgonMossBlock": 5440,
	"KryptonMossBlock": 5441,
	"XenonMossBlock": 5442,
	"VioletMossBlock": 5443,
	"RainbowMossBlock": 5444,
	"LavaMossBlockWall": 5445,
	"ArgonMossBlockWall": 5446,
	"KryptonMossBlockWall": 5447,
	"XenonMossBlockWall": 5448,
	"VioletMossBlockWall": 5449,
	"RainbowMossBlockWall": 5450,
	"ShimmerFallBlock": 5493,
	"ShimmerFallWall": 5494,
	"FallenStarWall": 5623,
	"FeywoodWall": 5711,
	"HallowedBrickWall": 5734,
	"EasterBlockWall": 5921,
	"GothicBrickWall": 5923,
	"FlinxFurBlockWall": 5925,
	"JellyfishBlockWall": 5927,
	"PineWoodBlock": 5930,
	"PineWoodBlockWall": 5931,
	"HarpyBlockWall": 5954,
	"MoonplateBlockWall": 5997,
	"LibrarianBlockWall": 6020,
	"SpikeBlockWall": 6043,
	"OfficeBlockWall": 6066,
	"ForbiddenBlockWall": 6089,
	"WaterBlockWall": 6110,
	"BoulderBlockWall": 6133,
}

const RECIPES := [
	{"result": "HayWall", "amount": 4, "ingredients": [["Hay", 1]]},
	{"result": "ChlorophyteBrickWall", "amount": 4, "ingredients": [["ChlorophyteBrick", 1]]},
	{"result": "CrimtaneBrickWall", "amount": 4, "ingredients": [["CrimtaneBrick", 1]]},
	{"result": "ShroomitePlatingWall", "amount": 4, "ingredients": [["ShroomitePlating", 1]]},
	{"result": "DesertFossilWall", "amount": 4, "ingredients": [["DesertFossil", 1]]},
	{"result": "SillyBalloonPinkWall", "amount": 4, "ingredients": [["SillyBalloonPink", 1]]},
	{"result": "SillyBalloonPurpleWall", "amount": 4, "ingredients": [["SillyBalloonPurple", 1]]},
	{"result": "SillyBalloonGreenWall", "amount": 4, "ingredients": [["SillyBalloonGreen", 1]]},
	{"result": "CrimstoneBrickWall", "amount": 4, "ingredients": [["CrimstoneBrick", 1]]},
	{"result": "SmoothSandstoneWall", "amount": 4, "ingredients": [["SmoothSandstone", 1]]},
	{"result": "GoldStarryGlassWall", "amount": 4, "ingredients": [["GoldStarryGlassBlock", 1]]},
	{"result": "BlueStarryGlassWall", "amount": 4, "ingredients": [["BlueStarryGlassBlock", 1]]},
	{"result": "LargeBambooBlockWall", "amount": 4, "ingredients": [["LargeBambooBlock", 1]]},
	{"result": "BambooBlockWall", "amount": 4, "ingredients": [["BambooBlock", 1]]},
	{"result": "EchoWall", "amount": 4, "ingredients": [["EchoBlock", 1]]},
	{"result": "ReefWall", "amount": 4, "ingredients": [["ReefBlock", 1]]},
	{"result": "PoopWall", "amount": 4, "ingredients": [["PoopBlock", 1]]},
	{"result": "ShimmerBrickWall", "amount": 4, "ingredients": [["ShimmerBrick", 1]]},
	{"result": "LunarRustBrickWall", "amount": 4, "ingredients": [["LunarRustBrick", 1]]},
	{"result": "DarkCelestialBrickWall", "amount": 4, "ingredients": [["DarkCelestialBrick", 1]]},
	{"result": "AstraBrickWall", "amount": 4, "ingredients": [["AstraBrick", 1]]},
	{"result": "CosmicEmberBrickWall", "amount": 4, "ingredients": [["CosmicEmberBrick", 1]]},
	{"result": "CryocoreBrickWall", "amount": 4, "ingredients": [["CryocoreBrick", 1]]},
	{"result": "MercuryBrickWall", "amount": 4, "ingredients": [["MercuryBrick", 1]]},
	{"result": "StarRoyaleBrickWall", "amount": 4, "ingredients": [["StarRoyaleBrick", 1]]},
	{"result": "HeavenforgeBrickWall", "amount": 4, "ingredients": [["HeavenforgeBrick", 1]]},
	{"result": "AncientBlueDungeonBrickWall", "amount": 4, "ingredients": [["AncientBlueDungeonBrick", 1]]},
	{"result": "AncientGreenDungeonBrickWall", "amount": 4, "ingredients": [["AncientGreenDungeonBrick", 1]]},
	{"result": "AncientPinkDungeonBrickWall", "amount": 4, "ingredients": [["AncientPinkDungeonBrick", 1]]},
	{"result": "AncientGoldBrickWall", "amount": 4, "ingredients": [["AncientGoldBrick", 1]]},
	{"result": "AncientSilverBrickWall", "amount": 4, "ingredients": [["AncientSilverBrick", 1]]},
	{"result": "AncientCopperBrickWall", "amount": 4, "ingredients": [["AncientCopperBrick", 1]]},
	{"result": "AncientCobaltBrickWall", "amount": 4, "ingredients": [["AncientCobaltBrick", 1]]},
	{"result": "AncientMythrilBrickWall", "amount": 4, "ingredients": [["AncientMythrilBrick", 1]]},
	{"result": "AncientObsidianBrickWall", "amount": 4, "ingredients": [["AncientObsidianBrick", 1]]},
	{"result": "AncientHellstoneBrickWall", "amount": 4, "ingredients": [["AncientHellstoneBrick", 1]]},
	{"result": "LavaMossBlockWall", "amount": 4, "ingredients": [["LavaMossBlock", 1]]},
	{"result": "ArgonMossBlockWall", "amount": 4, "ingredients": [["ArgonMossBlock", 1]]},
	{"result": "KryptonMossBlockWall", "amount": 4, "ingredients": [["KryptonMossBlock", 1]]},
	{"result": "XenonMossBlockWall", "amount": 4, "ingredients": [["XenonMossBlock", 1]]},
	{"result": "VioletMossBlockWall", "amount": 4, "ingredients": [["VioletMossBlock", 1]]},
	{"result": "RainbowMossBlockWall", "amount": 4, "ingredients": [["RainbowMossBlock", 1]]},
	{"result": "ShimmerFallWall", "amount": 4, "ingredients": [["ShimmerFallBlock", 1]]},
	{"result": "FallenStarWall", "amount": 4, "ingredients": [["FallenStarBlock", 1]]},
	{"result": "FeywoodWall", "amount": 4, "ingredients": [["Feywood", 1]]},
	{"result": "HallowedBrickWall", "amount": 4, "ingredients": [["HallowedBrick", 1]]},
	{"result": "EasterBlockWall", "amount": 4, "ingredients": [["EasterBlock", 1]]},
	{"result": "GothicBrickWall", "amount": 4, "ingredients": [["GothicBrick", 1]]},
	{"result": "FlinxFurBlockWall", "amount": 4, "ingredients": [["FlinxFurBlock", 1]]},
	{"result": "JellyfishBlockWall", "amount": 4, "ingredients": [["JellyfishBlock", 1]]},
	{"result": "PineWoodBlockWall", "amount": 4, "ingredients": [["PineWoodBlock", 1]]},
	{"result": "HarpyBlockWall", "amount": 4, "ingredients": [["HarpyBlock", 1]]},
	{"result": "MoonplateBlockWall", "amount": 4, "ingredients": [["MoonplateBlock", 1]]},
	{"result": "LibrarianBlockWall", "amount": 4, "ingredients": [["LibrarianBlock", 1]]},
	{"result": "SpikeBlockWall", "amount": 4, "ingredients": [["SpikeBlock", 1]]},
	{"result": "OfficeBlockWall", "amount": 4, "ingredients": [["OfficeBlock", 1]]},
	{"result": "ForbiddenBlockWall", "amount": 4, "ingredients": [["ForbiddenBlock", 1]]},
	{"result": "WaterBlockWall", "amount": 4, "ingredients": [["WaterBlock", 1]]},
	{"result": "BoulderBlockWall", "amount": 4, "ingredients": [["BoulderBlock", 1]]},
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


func test_remaining_furniture_batch8_items_and_recipes() -> void:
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
