extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"PurpleStainedGlass": 1267,
	"YellowStainedGlass": 1268,
	"BlueStainedGlass": 1269,
	"GreenStainedGlass": 1270,
	"RedStainedGlass": 1271,
	"MulticoloredStainedGlass": 1272,
	"SpookyBookcase": 2028,
	"LivingWoodBookcase": 2135,
	"ShadewoodBookcase": 2136,
	"BoneBookcase": 2138,
	"DynastyChandelier": 2224,
	"DynastyLamp": 2225,
	"DynastyLantern": 2226,
	"DynastyCandelabra": 2227,
	"DynastyChair": 2228,
	"DynastyChest": 2230,
	"DynastyBed": 2231,
	"DynastyBathtub": 2232,
	"DynastyBookcase": 2233,
	"DynastyCup": 2234,
	"DynastyBowl": 2235,
	"DynastyCandle": 2236,
	"GlassPiano": 2254,
	"DynastyTable": 2259,
	"WhiteDynastyWall": 2263,
	"BlueDynastyWall": 2264,
	"DynastyDoor": 2265,
	"PalmWoodPiano": 2531,
	"PalmWoodBookcase": 2536,
	"MushroomBookcase": 2540,
	"MushroomPiano": 2548,
	"BorealWoodBookcase": 2554,
	"BorealWoodPiano": 2565,
	"SlimeBookcase": 2569,
	"SlimePiano": 2580,
	"PumpkinBookcase": 2670,
	"PumpkinPiano": 2671,
	"MartianPiano": 2821,
	"MeteoritePiano": 3141,
	"MarblePiano": 3142,
	"GranitePiano": 3143,
	"MeteoriteBookcase": 3165,
	"MarbleBookcase": 3166,
	"GraniteBookcase": 3167,
	"DynastyPlatform": 3905,
	"DynastyDresser": 3912,
	"CrystalPiano": 3915,
	"DynastyPiano": 3916,
	"CrystalBookCase": 3917,
	"DynastySofa": 3919,
	"SolarPlatform": 4159,
	"VortexPlatform": 4180,
	"NebulaPlatform": 4201,
	"StardustPlatform": 4222,
	"OrangeStainedGlass": 4260,
	"SandstonePlatform": 4311,
	"BambooPlatform": 4580,
	"CoralPlatform": 5162,
	"BalloonPlatform": 5183,
	"AetheriumPlatform": 5562,
	"FallenStarPlatform": 5615,
	"FeywoodPlatform": 5703,
	"HallowedPlatform": 5726,
	"GothicPlatform": 5751,
	"CrimtanePlatform": 5791,
	"FlinxFurPlatform": 5833,
	"EasterPlatform": 5872,
	"JellyfishPlatform": 5912,
	"HarpyPlatform": 5946,
	"MoonplatePlatform": 5989,
	"LibrarianPlatform": 6012,
	"SpikePlatform": 6035,
	"OfficePlatform": 6058,
	"ForbiddenPlatform": 6081,
	"WaterPlatform": 6103,
	"BoulderPlatform": 6125,
}

const RECIPES := [
	{"result": "PurpleStainedGlass", "amount": 20, "ingredients": [["GlassWall", 20], ["Amethyst", 1]]},
	{"result": "YellowStainedGlass", "amount": 20, "ingredients": [["GlassWall", 20], ["Topaz", 1]]},
	{"result": "BlueStainedGlass", "amount": 20, "ingredients": [["GlassWall", 20], ["Sapphire", 1]]},
	{"result": "GreenStainedGlass", "amount": 20, "ingredients": [["GlassWall", 20], ["Emerald", 1]]},
	{"result": "RedStainedGlass", "amount": 20, "ingredients": [["GlassWall", 20], ["Ruby", 1]]},
	{"result": "MulticoloredStainedGlass", "amount": 50, "ingredients": [["GlassWall", 50], ["Amethyst", 1], ["Topaz", 1], ["Sapphire", 1], ["Emerald", 1], ["Ruby", 1]]},
	{"result": "SpookyBookcase", "amount": 1, "ingredients": [["SpookyWood", 20], ["Book", 10]]},
	{"result": "LivingWoodBookcase", "amount": 1, "ingredients": [["Wood", 20], ["Book", 10]]},
	{"result": "ShadewoodBookcase", "amount": 1, "ingredients": [["Shadewood", 20], ["Book", 10]]},
	{"result": "BoneBookcase", "amount": 1, "ingredients": [["Bone", 20], ["Book", 10]]},
	{"result": "DynastyChandelier", "amount": 1, "ingredients": [["DynastyWood", 4], ["Torch", 4]]},
	{"result": "DynastyLamp", "amount": 1, "ingredients": [["Torch", 1], ["DynastyWood", 3]]},
	{"result": "DynastyLantern", "amount": 1, "ingredients": [["DynastyWood", 6], ["Torch", 1]]},
	{"result": "DynastyCandelabra", "amount": 1, "ingredients": [["DynastyWood", 5], ["Torch", 3]]},
	{"result": "DynastyChair", "amount": 1, "ingredients": [["DynastyWood", 4]]},
	{"result": "DynastyChest", "amount": 1, "ingredients": [["DynastyWood", 8], ["IronBar", 2]]},
	{"result": "DynastyBed", "amount": 1, "ingredients": [["DynastyWood", 15], ["Silk", 5]]},
	{"result": "DynastyBathtub", "amount": 1, "ingredients": [["DynastyWood", 14], ["IronBar", 2]]},
	{"result": "DynastyBookcase", "amount": 1, "ingredients": [["DynastyWood", 20], ["Book", 10]]},
	{"result": "DynastyCup", "amount": 1, "ingredients": [["DynastyWood", 2]]},
	{"result": "DynastyBowl", "amount": 1, "ingredients": [["DynastyWood", 2]]},
	{"result": "DynastyCandle", "amount": 1, "ingredients": [["DynastyWood", 4], ["Torch", 1]]},
	{"result": "GlassPiano", "amount": 1, "ingredients": [["Bone", 4], ["Glass", 15], ["Book", 1]]},
	{"result": "DynastyTable", "amount": 1, "ingredients": [["DynastyWood", 8]]},
	{"result": "WhiteDynastyWall", "amount": 4, "ingredients": [["DynastyWood", 1]]},
	{"result": "BlueDynastyWall", "amount": 4, "ingredients": [["DynastyWood", 1]]},
	{"result": "DynastyDoor", "amount": 1, "ingredients": [["DynastyWood", 6]]},
	{"result": "PalmWoodPiano", "amount": 1, "ingredients": [["Bone", 4], ["PalmWood", 15], ["Book", 1]]},
	{"result": "PalmWoodBookcase", "amount": 1, "ingredients": [["PalmWood", 20], ["Book", 10]]},
	{"result": "MushroomBookcase", "amount": 1, "ingredients": [["GlowingMushroom", 20], ["Book", 10]]},
	{"result": "MushroomPiano", "amount": 1, "ingredients": [["Bone", 4], ["GlowingMushroom", 15], ["Book", 1]]},
	{"result": "BorealWoodBookcase", "amount": 1, "ingredients": [["BorealWood", 20], ["Book", 10]]},
	{"result": "BorealWoodPiano", "amount": 1, "ingredients": [["Bone", 4], ["BorealWood", 15], ["Book", 1]]},
	{"result": "SlimeBookcase", "amount": 1, "ingredients": [["SlimeBlock", 20], ["Book", 10]]},
	{"result": "SlimePiano", "amount": 1, "ingredients": [["Bone", 4], ["SlimeBlock", 15], ["Book", 1]]},
	{"result": "PumpkinBookcase", "amount": 1, "ingredients": [["Pumpkin", 20], ["Book", 10]]},
	{"result": "PumpkinPiano", "amount": 1, "ingredients": [["Bone", 4], ["Pumpkin", 15], ["Book", 1]]},
	{"result": "MartianPiano", "amount": 1, "ingredients": [["Bone", 4], ["MartianConduitPlating", 15], ["Book", 1]]},
	{"result": "MeteoritePiano", "amount": 1, "ingredients": [["Bone", 4], ["MeteoriteBrick", 15], ["Book", 1]]},
	{"result": "MarblePiano", "amount": 1, "ingredients": [["Bone", 4], ["MarbleBlock", 15], ["Book", 1]]},
	{"result": "GranitePiano", "amount": 1, "ingredients": [["Bone", 4], ["GraniteBlock", 15], ["Book", 1]]},
	{"result": "MeteoriteBookcase", "amount": 1, "ingredients": [["MeteoriteBrick", 20], ["Book", 10]]},
	{"result": "MarbleBookcase", "amount": 1, "ingredients": [["MarbleBlock", 20], ["Book", 10]]},
	{"result": "GraniteBookcase", "amount": 1, "ingredients": [["GraniteBlock", 20], ["Book", 10]]},
	{"result": "DynastyPlatform", "amount": 2, "ingredients": [["DynastyWood", 1]]},
	{"result": "DynastyDresser", "amount": 1, "ingredients": [["DynastyWood", 16]]},
	{"result": "CrystalPiano", "amount": 1, "ingredients": [["Bone", 4], ["CrystalBlock", 40], ["Book", 1]]},
	{"result": "DynastyPiano", "amount": 1, "ingredients": [["Bone", 4], ["DynastyWood", 15], ["Book", 1]]},
	{"result": "CrystalBookCase", "amount": 1, "ingredients": [["CrystalBlock", 50], ["Book", 10]]},
	{"result": "DynastySofa", "amount": 1, "ingredients": [["DynastyWood", 5], ["Silk", 2]]},
	{"result": "SolarPlatform", "amount": 2, "ingredients": [["SolarBrick", 1]]},
	{"result": "VortexPlatform", "amount": 2, "ingredients": [["VortexBrick", 1]]},
	{"result": "NebulaPlatform", "amount": 2, "ingredients": [["NebulaBrick", 1]]},
	{"result": "StardustPlatform", "amount": 2, "ingredients": [["StardustBrick", 1]]},
	{"result": "OrangeStainedGlass", "amount": 20, "ingredients": [["GlassWall", 20], ["Amber", 1]]},
	{"result": "SandstonePlatform", "amount": 2, "ingredients": [["SmoothSandstone", 1]]},
	{"result": "BambooPlatform", "amount": 2, "ingredients": [["BambooBlock", 1]]},
	{"result": "CoralPlatform", "amount": 2, "ingredients": [["ReefBlock", 1]]},
	{"result": "BalloonPlatform", "amount": 2, "ingredients": [["SillyBalloonGreen", 1]]},
	{"result": "AetheriumPlatform", "amount": 2, "ingredients": [["ShimmerBrick", 1]]},
	{"result": "FallenStarPlatform", "amount": 2, "ingredients": [["FallenStarBlock", 1]]},
	{"result": "FeywoodPlatform", "amount": 2, "ingredients": [["Feywood", 1]]},
	{"result": "HallowedPlatform", "amount": 2, "ingredients": [["HallowedBrick", 1]]},
	{"result": "GothicPlatform", "amount": 2, "ingredients": [["GothicBrick", 1]]},
	{"result": "CrimtanePlatform", "amount": 2, "ingredients": [["CrimtaneBrick", 1]]},
	{"result": "FlinxFurPlatform", "amount": 2, "ingredients": [["FlinxFurBlock", 1]]},
	{"result": "EasterPlatform", "amount": 2, "ingredients": [["EasterBlock", 1]]},
	{"result": "JellyfishPlatform", "amount": 2, "ingredients": [["JellyfishBlock", 1]]},
	{"result": "HarpyPlatform", "amount": 2, "ingredients": [["HarpyBlock", 1]]},
	{"result": "MoonplatePlatform", "amount": 2, "ingredients": [["MoonplateBlock", 1]]},
	{"result": "LibrarianPlatform", "amount": 2, "ingredients": [["LibrarianBlock", 1]]},
	{"result": "SpikePlatform", "amount": 2, "ingredients": [["SpikeBlock", 1]]},
	{"result": "OfficePlatform", "amount": 2, "ingredients": [["OfficeBlock", 1]]},
	{"result": "ForbiddenPlatform", "amount": 2, "ingredients": [["ForbiddenBlock", 1]]},
	{"result": "WaterPlatform", "amount": 2, "ingredients": [["WaterBlock", 1]]},
	{"result": "BoulderPlatform", "amount": 2, "ingredients": [["BoulderBlock", 1]]},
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


func test_remaining_furniture_batch7_items_and_recipes() -> void:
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
		assert_bool(player.CraftItem(result_id)).override_failure_message(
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
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	await Helper.dispose_world(self, world)
