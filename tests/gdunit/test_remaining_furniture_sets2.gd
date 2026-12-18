extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"GothicChair": 1509,
	"GothicTable": 1510,
	"AetheriumBathtub": 5548,
	"AetheriumBed": 5549,
	"AetheriumBookcase": 5550,
	"AetheriumDresser": 5551,
	"AetheriumCandelabra": 5552,
	"AetheriumCandle": 5553,
	"AetheriumChair": 5554,
	"AetheriumChandelier": 5555,
	"AetheriumChest": 5556,
	"AetheriumClock": 5557,
	"AetheriumDoor": 5558,
	"AetheriumLamp": 5559,
	"AetheriumLantern": 5560,
	"AetheriumPiano": 5561,
	"AetheriumSink": 5563,
	"AetheriumSofa": 5564,
	"AetheriumTable": 5565,
	"FallenStarBathtub": 5601,
	"FallenStarBed": 5602,
	"FallenStarBookcase": 5603,
	"FallenStarDresser": 5604,
	"FallenStarCandelabra": 5605,
	"FallenStarCandle": 5606,
	"FallenStarChair": 5607,
	"FallenStarChandelier": 5608,
	"FallenStarChest": 5609,
	"FallenStarClock": 5610,
	"FallenStarDoor": 5611,
	"FallenStarLamp": 5612,
	"FallenStarLantern": 5613,
	"FallenStarPiano": 5614,
	"FallenStarSink": 5616,
	"FallenStarSofa": 5617,
	"FallenStarTable": 5618,
	"FeywoodBathtub": 5689,
	"FeywoodBed": 5690,
	"FeywoodBookcase": 5691,
	"FeywoodDresser": 5692,
	"FeywoodCandelabra": 5693,
	"FeywoodCandle": 5694,
	"FeywoodChair": 5695,
	"FeywoodChandelier": 5696,
	"FeywoodChest": 5697,
	"FeywoodClock": 5698,
	"FeywoodDoor": 5699,
	"FeywoodLamp": 5700,
	"FeywoodLantern": 5701,
	"FeywoodPiano": 5702,
	"FeywoodSink": 5704,
	"FeywoodSofa": 5705,
	"FeywoodTable": 5706,
	"HallowedBathtub": 5712,
	"HallowedBed": 5713,
	"HallowedBookcase": 5714,
	"HallowedDresser": 5715,
	"HallowedCandelabra": 5716,
	"HallowedCandle": 5717,
	"HallowedChair": 5718,
	"HallowedChandelier": 5719,
	"HallowedFurnitureChest": 5720,
	"HallowedClock": 5721,
	"HallowedDoor": 5722,
	"HallowedLamp": 5723,
	"HallowedLantern": 5724,
	"HallowedPiano": 5725,
	"HallowedSink": 5727,
	"HallowedSofa": 5728,
	"HallowedTable": 5729,
	"GothicBathtub": 5739,
	"GothicBed": 5740,
	"GothicDresser": 5741,
	"GothicCandelabra": 5742,
	"GothicCandle": 5743,
	"GothicChandelier": 5744,
	"GothicChest": 5745,
	"GothicClock": 5746,
	"GothicDoor": 5747,
	"GothicLamp": 5748,
	"GothicLantern": 5749,
	"GothicPiano": 5750,
	"GothicSink": 5752,
	"GothicSofa": 5753,
	"DemoniteBathtub": 5756,
	"DemoniteBed": 5757,
	"DemoniteBookcase": 5758,
	"DemoniteCandelabra": 5759,
	"DemoniteCandle": 5760,
	"DemoniteChair": 5761,
	"DemoniteChandelier": 5762,
	"DemoniteChest": 5763,
	"DemoniteClock": 5764,
	"DemoniteDoor": 5765,
	"DemoniteDresser": 5766,
	"DemoniteLamp": 5767,
	"DemoniteLantern": 5768,
	"DemonitePiano": 5769,
	"DemoniteSink": 5771,
	"DemoniteSofa": 5772,
	"DemoniteTable": 5773,
}

const RECIPES := [
	{"result": "GothicChair", "amount": 1, "ingredients": [["GothicBrick", 4]]},
	{"result": "GothicTable", "amount": 1, "ingredients": [["GothicBrick", 8]]},
	{"result": "AetheriumBathtub", "amount": 1, "ingredients": [["ShimmerBrick", 14]]},
	{"result": "AetheriumBed", "amount": 1, "ingredients": [["ShimmerBrick", 15], ["Silk", 5]]},
	{"result": "AetheriumBookcase", "amount": 1, "ingredients": [["ShimmerBrick", 20], ["Book", 10]]},
	{"result": "AetheriumDresser", "amount": 1, "ingredients": [["ShimmerBrick", 16]]},
	{"result": "AetheriumCandelabra", "amount": 1, "ingredients": [["ShimmerBrick", 5], ["Torch", 3]]},
	{"result": "AetheriumCandle", "amount": 1, "ingredients": [["ShimmerBrick", 4], ["Torch", 1]]},
	{"result": "AetheriumChair", "amount": 1, "ingredients": [["ShimmerBrick", 4]]},
	{"result": "AetheriumChandelier", "amount": 1, "ingredients": [["ShimmerBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "AetheriumChest", "amount": 1, "ingredients": [["ShimmerBrick", 8], ["IronBar", 2]]},
	{"result": "AetheriumClock", "amount": 1, "ingredients": [["ShimmerBrick", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "AetheriumDoor", "amount": 1, "ingredients": [["ShimmerBrick", 6]]},
	{"result": "AetheriumLamp", "amount": 1, "ingredients": [["Torch", 1], ["ShimmerBrick", 3]]},
	{"result": "AetheriumLantern", "amount": 1, "ingredients": [["ShimmerBrick", 6], ["Torch", 1]]},
	{"result": "AetheriumPiano", "amount": 1, "ingredients": [["ShimmerBrick", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "AetheriumSink", "amount": 1, "ingredients": [["ShimmerBrick", 6], ["WaterBucket", 1]]},
	{"result": "AetheriumSofa", "amount": 1, "ingredients": [["ShimmerBrick", 5], ["Silk", 2]]},
	{"result": "AetheriumTable", "amount": 1, "ingredients": [["ShimmerBrick", 8]]},
	{"result": "FallenStarBathtub", "amount": 1, "ingredients": [["FallenStarBlock", 14]]},
	{"result": "FallenStarBed", "amount": 1, "ingredients": [["FallenStarBlock", 15], ["Silk", 5]]},
	{"result": "FallenStarBookcase", "amount": 1, "ingredients": [["FallenStarBlock", 20], ["Book", 10]]},
	{"result": "FallenStarDresser", "amount": 1, "ingredients": [["FallenStarBlock", 16]]},
	{"result": "FallenStarCandelabra", "amount": 1, "ingredients": [["FallenStarBlock", 5], ["Torch", 3]]},
	{"result": "FallenStarCandle", "amount": 1, "ingredients": [["FallenStarBlock", 4], ["Torch", 1]]},
	{"result": "FallenStarChair", "amount": 1, "ingredients": [["FallenStarBlock", 4]]},
	{"result": "FallenStarChandelier", "amount": 1, "ingredients": [["FallenStarBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "FallenStarChest", "amount": 1, "ingredients": [["FallenStarBlock", 8], ["IronBar", 2]]},
	{"result": "FallenStarClock", "amount": 1, "ingredients": [["FallenStarBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "FallenStarDoor", "amount": 1, "ingredients": [["FallenStarBlock", 6]]},
	{"result": "FallenStarLamp", "amount": 1, "ingredients": [["Torch", 1], ["FallenStarBlock", 3]]},
	{"result": "FallenStarLantern", "amount": 1, "ingredients": [["FallenStarBlock", 6], ["Torch", 1]]},
	{"result": "FallenStarPiano", "amount": 1, "ingredients": [["FallenStarBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "FallenStarSink", "amount": 1, "ingredients": [["FallenStarBlock", 6], ["WaterBucket", 1]]},
	{"result": "FallenStarSofa", "amount": 1, "ingredients": [["FallenStarBlock", 5], ["Silk", 2]]},
	{"result": "FallenStarTable", "amount": 1, "ingredients": [["FallenStarBlock", 8]]},
	{"result": "FeywoodBathtub", "amount": 1, "ingredients": [["Feywood", 14]]},
	{"result": "FeywoodBed", "amount": 1, "ingredients": [["Feywood", 15], ["Silk", 5]]},
	{"result": "FeywoodBookcase", "amount": 1, "ingredients": [["Feywood", 20], ["Book", 10]]},
	{"result": "FeywoodDresser", "amount": 1, "ingredients": [["Feywood", 16]]},
	{"result": "FeywoodCandelabra", "amount": 1, "ingredients": [["Feywood", 5], ["Torch", 3]]},
	{"result": "FeywoodCandle", "amount": 1, "ingredients": [["Feywood", 4], ["Torch", 1]]},
	{"result": "FeywoodChair", "amount": 1, "ingredients": [["Feywood", 4]]},
	{"result": "FeywoodChandelier", "amount": 1, "ingredients": [["Feywood", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "FeywoodChest", "amount": 1, "ingredients": [["Feywood", 8], ["IronBar", 2]]},
	{"result": "FeywoodClock", "amount": 1, "ingredients": [["Feywood", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "FeywoodDoor", "amount": 1, "ingredients": [["Feywood", 6]]},
	{"result": "FeywoodLamp", "amount": 1, "ingredients": [["Torch", 1], ["Feywood", 3]]},
	{"result": "FeywoodLantern", "amount": 1, "ingredients": [["Feywood", 6], ["Torch", 1]]},
	{"result": "FeywoodPiano", "amount": 1, "ingredients": [["Feywood", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "FeywoodSink", "amount": 1, "ingredients": [["Feywood", 6], ["WaterBucket", 1]]},
	{"result": "FeywoodSofa", "amount": 1, "ingredients": [["Feywood", 5], ["Silk", 2]]},
	{"result": "FeywoodTable", "amount": 1, "ingredients": [["Feywood", 8]]},
	{"result": "HallowedBathtub", "amount": 1, "ingredients": [["HallowedBrick", 14]]},
	{"result": "HallowedBed", "amount": 1, "ingredients": [["HallowedBrick", 15], ["Silk", 5]]},
	{"result": "HallowedBookcase", "amount": 1, "ingredients": [["HallowedBrick", 20], ["Book", 10]]},
	{"result": "HallowedDresser", "amount": 1, "ingredients": [["HallowedBrick", 16]]},
	{"result": "HallowedCandelabra", "amount": 1, "ingredients": [["HallowedBrick", 5], ["Torch", 3]]},
	{"result": "HallowedCandle", "amount": 1, "ingredients": [["HallowedBrick", 4], ["Torch", 1]]},
	{"result": "HallowedChair", "amount": 1, "ingredients": [["HallowedBrick", 4]]},
	{"result": "HallowedChandelier", "amount": 1, "ingredients": [["HallowedBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "HallowedFurnitureChest", "amount": 1, "ingredients": [["HallowedBrick", 8], ["IronBar", 2]]},
	{"result": "HallowedClock", "amount": 1, "ingredients": [["HallowedBrick", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "HallowedDoor", "amount": 1, "ingredients": [["HallowedBrick", 6]]},
	{"result": "HallowedLamp", "amount": 1, "ingredients": [["Torch", 1], ["HallowedBrick", 3]]},
	{"result": "HallowedLantern", "amount": 1, "ingredients": [["HallowedBrick", 6], ["Torch", 1]]},
	{"result": "HallowedPiano", "amount": 1, "ingredients": [["HallowedBrick", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "HallowedSink", "amount": 1, "ingredients": [["HallowedBrick", 6], ["WaterBucket", 1]]},
	{"result": "HallowedSofa", "amount": 1, "ingredients": [["HallowedBrick", 5], ["Silk", 2]]},
	{"result": "HallowedTable", "amount": 1, "ingredients": [["HallowedBrick", 8]]},
	{"result": "GothicBathtub", "amount": 1, "ingredients": [["GothicBrick", 14]]},
	{"result": "GothicBed", "amount": 1, "ingredients": [["GothicBrick", 15], ["Silk", 5]]},
	{"result": "GothicDresser", "amount": 1, "ingredients": [["GothicBrick", 16]]},
	{"result": "GothicCandelabra", "amount": 1, "ingredients": [["GothicBrick", 5], ["Torch", 3]]},
	{"result": "GothicCandle", "amount": 1, "ingredients": [["GothicBrick", 4], ["Torch", 1]]},
	{"result": "GothicChandelier", "amount": 1, "ingredients": [["GothicBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "GothicChest", "amount": 1, "ingredients": [["GothicBrick", 8], ["IronBar", 2]]},
	{"result": "GothicClock", "amount": 1, "ingredients": [["GothicBrick", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "GothicDoor", "amount": 1, "ingredients": [["GothicBrick", 6]]},
	{"result": "GothicLamp", "amount": 1, "ingredients": [["Torch", 1], ["GothicBrick", 3]]},
	{"result": "GothicLantern", "amount": 1, "ingredients": [["GothicBrick", 6], ["Torch", 1]]},
	{"result": "GothicPiano", "amount": 1, "ingredients": [["GothicBrick", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "GothicSink", "amount": 1, "ingredients": [["GothicBrick", 6], ["WaterBucket", 1]]},
	{"result": "GothicSofa", "amount": 1, "ingredients": [["GothicBrick", 5], ["Silk", 2]]},
	{"result": "DemoniteBathtub", "amount": 1, "ingredients": [["DemoniteBrick", 14]]},
	{"result": "DemoniteBed", "amount": 1, "ingredients": [["DemoniteBrick", 15], ["Silk", 5]]},
	{"result": "DemoniteBookcase", "amount": 1, "ingredients": [["DemoniteBrick", 20], ["Book", 10]]},
	{"result": "DemoniteCandelabra", "amount": 1, "ingredients": [["DemoniteBrick", 5], ["Torch", 3]]},
	{"result": "DemoniteCandle", "amount": 1, "ingredients": [["DemoniteBrick", 4], ["Torch", 1]]},
	{"result": "DemoniteChair", "amount": 1, "ingredients": [["DemoniteBrick", 4]]},
	{"result": "DemoniteChandelier", "amount": 1, "ingredients": [["DemoniteBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "DemoniteChest", "amount": 1, "ingredients": [["DemoniteBrick", 8], ["IronBar", 2]]},
	{"result": "DemoniteClock", "amount": 1, "ingredients": [["DemoniteBrick", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "DemoniteDoor", "amount": 1, "ingredients": [["DemoniteBrick", 6]]},
	{"result": "DemoniteDresser", "amount": 1, "ingredients": [["DemoniteBrick", 16]]},
	{"result": "DemoniteLamp", "amount": 1, "ingredients": [["Torch", 1], ["DemoniteBrick", 3]]},
	{"result": "DemoniteLantern", "amount": 1, "ingredients": [["DemoniteBrick", 6], ["Torch", 1]]},
	{"result": "DemonitePiano", "amount": 1, "ingredients": [["DemoniteBrick", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "DemoniteSink", "amount": 1, "ingredients": [["DemoniteBrick", 6], ["WaterBucket", 1]]},
	{"result": "DemoniteSofa", "amount": 1, "ingredients": [["DemoniteBrick", 5], ["Silk", 2]]},
	{"result": "DemoniteTable", "amount": 1, "ingredients": [["DemoniteBrick", 8]]},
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


func test_remaining_furniture_set2_items_and_recipes() -> void:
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
