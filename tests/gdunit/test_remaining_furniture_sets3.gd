extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"WaterChest": 1298,
	"PineDoor": 1924,
	"PineChair": 1925,
	"PineTable": 1926,
	"StoneDoor": 4415,
	"PineBathtub": 5840,
	"PineBed": 5841,
	"PineBookcase": 5842,
	"PineCandelabra": 5843,
	"PineCandle": 5844,
	"PineChandelier": 5845,
	"PineChest": 5846,
	"PineClock": 5847,
	"PineDresser": 5848,
	"PineLamp": 5849,
	"PineLantern": 5850,
	"PinePiano": 5851,
	"PineSink": 5853,
	"PineSofa": 5854,
	"PineToilet": 5855,
	"PineWorkbench": 5856,
	"StoneBathtub": 5879,
	"StoneBed": 5880,
	"StoneBookcase": 5881,
	"StoneCandelabra": 5882,
	"StoneCandle": 5883,
	"StoneChair": 5884,
	"StoneChandelier": 5885,
	"StoneChest": 5886,
	"StoneClock": 5887,
	"StoneDresser": 5888,
	"StoneLamp": 5889,
	"StoneLantern": 5890,
	"StonePiano": 5891,
	"StoneSink": 5892,
	"StoneSofa": 5893,
	"StoneTable": 5894,
	"StoneToilet": 5895,
	"StoneWorkbench": 5896,
	"CloudBathtub": 5955,
	"CloudBed": 5956,
	"CloudBookcase": 5957,
	"CloudCandelabra": 5958,
	"CloudCandle": 5959,
	"CloudChair": 5960,
	"CloudChandelier": 5961,
	"CloudChest": 5962,
	"CloudClock": 5963,
	"CloudDoor": 5964,
	"CloudDresser": 5965,
	"CloudLamp": 5966,
	"CloudLantern": 5967,
	"CloudPiano": 5968,
	"CloudSink": 5969,
	"CloudSofa": 5970,
	"CloudTable": 5971,
	"CloudToilet": 5972,
	"CloudWorkbench": 5973,
	"OfficeBathtub": 6044,
	"OfficeBed": 6045,
	"OfficeBookcase": 6046,
	"OfficeCandelabra": 6047,
	"OfficeCandle": 6048,
	"OfficeChair": 6049,
	"OfficeChandelier": 6050,
	"OfficeChest": 6051,
	"OfficeClock": 6052,
	"OfficeDoor": 6053,
	"OfficeDresser": 6054,
	"OfficeLamp": 6055,
	"OfficeLantern": 6056,
	"OfficePiano": 6057,
	"OfficeSink": 6059,
	"OfficeSofa": 6060,
	"OfficeTable": 6061,
	"OfficeToilet": 6062,
	"OfficeWorkbench": 6063,
	"ForbiddenBathtub": 6067,
	"ForbiddenBed": 6068,
	"ForbiddenBookcase": 6069,
	"ForbiddenCandelabra": 6070,
	"ForbiddenCandle": 6071,
	"ForbiddenChair": 6072,
	"ForbiddenChandelier": 6073,
	"ForbiddenChest": 6074,
	"ForbiddenClock": 6075,
	"ForbiddenDoor": 6076,
	"ForbiddenDresser": 6077,
	"ForbiddenLamp": 6078,
	"ForbiddenLantern": 6079,
	"ForbiddenPiano": 6080,
	"ForbiddenSink": 6082,
	"ForbiddenSofa": 6083,
	"ForbiddenTable": 6084,
	"ForbiddenToilet": 6085,
	"ForbiddenWorkbench": 6086,
	"WaterBathtub": 6090,
	"WaterBed": 6091,
	"WaterBookcase": 6092,
	"WaterCandelabra": 6093,
	"WaterFurnitureCandle": 6094,
	"WaterChair": 6095,
	"WaterChandelier": 6096,
	"WaterClock": 6097,
	"WaterDoor": 6098,
	"WaterDresser": 6099,
	"WaterLamp": 6100,
	"WaterLantern": 6101,
	"WaterPiano": 6102,
	"WaterSink": 6104,
	"WaterSofa": 6105,
	"WaterTable": 6106,
	"WaterToilet": 6107,
	"WaterWorkbench": 6108,
}

const RECIPES := [
	{"result": "WaterChest", "amount": 1, "ingredients": [["WaterBlock", 8], ["IronBar", 2]]},
	{"result": "PineDoor", "amount": 1, "ingredients": [["PineTreeBlock", 6]]},
	{"result": "PineChair", "amount": 1, "ingredients": [["PineTreeBlock", 4]]},
	{"result": "PineTable", "amount": 1, "ingredients": [["PineTreeBlock", 8]]},
	{"result": "StoneDoor", "amount": 1, "ingredients": [["GrayBrick", 6]]},
	{"result": "PineBathtub", "amount": 1, "ingredients": [["PineTreeBlock", 14]]},
	{"result": "PineBed", "amount": 1, "ingredients": [["PineTreeBlock", 15], ["Silk", 5]]},
	{"result": "PineBookcase", "amount": 1, "ingredients": [["PineTreeBlock", 20], ["Book", 10]]},
	{"result": "PineCandelabra", "amount": 1, "ingredients": [["PineTreeBlock", 5], ["Torch", 3]]},
	{"result": "PineCandle", "amount": 1, "ingredients": [["PineTreeBlock", 4], ["Torch", 1]]},
	{"result": "PineChandelier", "amount": 1, "ingredients": [["PineTreeBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "PineChest", "amount": 1, "ingredients": [["PineTreeBlock", 8], ["IronBar", 2]]},
	{"result": "PineClock", "amount": 1, "ingredients": [["PineTreeBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "PineDresser", "amount": 1, "ingredients": [["PineTreeBlock", 16]]},
	{"result": "PineLamp", "amount": 1, "ingredients": [["Torch", 1], ["PineTreeBlock", 3]]},
	{"result": "PineLantern", "amount": 1, "ingredients": [["PineTreeBlock", 6], ["Torch", 1]]},
	{"result": "PinePiano", "amount": 1, "ingredients": [["PineTreeBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "PineSink", "amount": 1, "ingredients": [["PineTreeBlock", 6], ["WaterBucket", 1]]},
	{"result": "PineSofa", "amount": 1, "ingredients": [["PineTreeBlock", 5], ["Silk", 2]]},
	{"result": "PineToilet", "amount": 1, "ingredients": [["PineTreeBlock", 6]]},
	{"result": "PineWorkbench", "amount": 1, "ingredients": [["PineTreeBlock", 10]]},
	{"result": "StoneBathtub", "amount": 1, "ingredients": [["GrayBrick", 14]]},
	{"result": "StoneBed", "amount": 1, "ingredients": [["GrayBrick", 15], ["Silk", 5]]},
	{"result": "StoneBookcase", "amount": 1, "ingredients": [["GrayBrick", 20], ["Book", 10]]},
	{"result": "StoneCandelabra", "amount": 1, "ingredients": [["GrayBrick", 5], ["Torch", 3]]},
	{"result": "StoneCandle", "amount": 1, "ingredients": [["GrayBrick", 4], ["Torch", 1]]},
	{"result": "StoneChair", "amount": 1, "ingredients": [["GrayBrick", 4]]},
	{"result": "StoneChandelier", "amount": 1, "ingredients": [["GrayBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "StoneChest", "amount": 1, "ingredients": [["GrayBrick", 8], ["IronBar", 2]]},
	{"result": "StoneClock", "amount": 1, "ingredients": [["GrayBrick", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "StoneDresser", "amount": 1, "ingredients": [["GrayBrick", 16]]},
	{"result": "StoneLamp", "amount": 1, "ingredients": [["Torch", 1], ["GrayBrick", 3]]},
	{"result": "StoneLantern", "amount": 1, "ingredients": [["GrayBrick", 6], ["Torch", 1]]},
	{"result": "StonePiano", "amount": 1, "ingredients": [["GrayBrick", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "StoneSink", "amount": 1, "ingredients": [["GrayBrick", 6], ["WaterBucket", 1]]},
	{"result": "StoneSofa", "amount": 1, "ingredients": [["GrayBrick", 5], ["Silk", 2]]},
	{"result": "StoneTable", "amount": 1, "ingredients": [["GrayBrick", 8]]},
	{"result": "StoneToilet", "amount": 1, "ingredients": [["GrayBrick", 6]]},
	{"result": "StoneWorkbench", "amount": 1, "ingredients": [["GrayBrick", 10]]},
	{"result": "CloudBathtub", "amount": 1, "ingredients": [["Cloud", 14]]},
	{"result": "CloudBed", "amount": 1, "ingredients": [["Cloud", 15], ["Silk", 5]]},
	{"result": "CloudBookcase", "amount": 1, "ingredients": [["Cloud", 20], ["Book", 10]]},
	{"result": "CloudCandelabra", "amount": 1, "ingredients": [["Cloud", 5], ["Torch", 3]]},
	{"result": "CloudCandle", "amount": 1, "ingredients": [["Cloud", 4], ["Torch", 1]]},
	{"result": "CloudChair", "amount": 1, "ingredients": [["Cloud", 4]]},
	{"result": "CloudChandelier", "amount": 1, "ingredients": [["Cloud", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "CloudChest", "amount": 1, "ingredients": [["Cloud", 8], ["IronBar", 2]]},
	{"result": "CloudClock", "amount": 1, "ingredients": [["Cloud", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "CloudDoor", "amount": 1, "ingredients": [["Cloud", 6]]},
	{"result": "CloudDresser", "amount": 1, "ingredients": [["Cloud", 16]]},
	{"result": "CloudLamp", "amount": 1, "ingredients": [["Torch", 1], ["Cloud", 3]]},
	{"result": "CloudLantern", "amount": 1, "ingredients": [["Cloud", 6], ["Torch", 1]]},
	{"result": "CloudPiano", "amount": 1, "ingredients": [["Cloud", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "CloudSink", "amount": 1, "ingredients": [["Cloud", 6], ["WaterBucket", 1]]},
	{"result": "CloudSofa", "amount": 1, "ingredients": [["Cloud", 5], ["Silk", 2]]},
	{"result": "CloudTable", "amount": 1, "ingredients": [["Cloud", 8]]},
	{"result": "CloudToilet", "amount": 1, "ingredients": [["Cloud", 6]]},
	{"result": "CloudWorkbench", "amount": 1, "ingredients": [["Cloud", 10]]},
	{"result": "OfficeBathtub", "amount": 1, "ingredients": [["OfficeBlock", 14]]},
	{"result": "OfficeBed", "amount": 1, "ingredients": [["OfficeBlock", 15], ["Silk", 5]]},
	{"result": "OfficeBookcase", "amount": 1, "ingredients": [["OfficeBlock", 20], ["Book", 10]]},
	{"result": "OfficeCandelabra", "amount": 1, "ingredients": [["OfficeBlock", 5], ["Torch", 3]]},
	{"result": "OfficeCandle", "amount": 1, "ingredients": [["OfficeBlock", 4], ["Torch", 1]]},
	{"result": "OfficeChair", "amount": 1, "ingredients": [["OfficeBlock", 4]]},
	{"result": "OfficeChandelier", "amount": 1, "ingredients": [["OfficeBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "OfficeChest", "amount": 1, "ingredients": [["OfficeBlock", 8], ["IronBar", 2]]},
	{"result": "OfficeClock", "amount": 1, "ingredients": [["OfficeBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "OfficeDoor", "amount": 1, "ingredients": [["OfficeBlock", 6]]},
	{"result": "OfficeDresser", "amount": 1, "ingredients": [["OfficeBlock", 16]]},
	{"result": "OfficeLamp", "amount": 1, "ingredients": [["Torch", 1], ["OfficeBlock", 3]]},
	{"result": "OfficeLantern", "amount": 1, "ingredients": [["OfficeBlock", 6], ["Torch", 1]]},
	{"result": "OfficePiano", "amount": 1, "ingredients": [["OfficeBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "OfficeSink", "amount": 1, "ingredients": [["OfficeBlock", 6], ["WaterBucket", 1]]},
	{"result": "OfficeSofa", "amount": 1, "ingredients": [["OfficeBlock", 5], ["Silk", 2]]},
	{"result": "OfficeTable", "amount": 1, "ingredients": [["OfficeBlock", 8]]},
	{"result": "OfficeToilet", "amount": 1, "ingredients": [["OfficeBlock", 6]]},
	{"result": "OfficeWorkbench", "amount": 1, "ingredients": [["OfficeBlock", 10]]},
	{"result": "ForbiddenBathtub", "amount": 1, "ingredients": [["ForbiddenBlock", 14]]},
	{"result": "ForbiddenBed", "amount": 1, "ingredients": [["ForbiddenBlock", 15], ["Silk", 5]]},
	{"result": "ForbiddenBookcase", "amount": 1, "ingredients": [["ForbiddenBlock", 20], ["Book", 10]]},
	{"result": "ForbiddenCandelabra", "amount": 1, "ingredients": [["ForbiddenBlock", 5], ["Torch", 3]]},
	{"result": "ForbiddenCandle", "amount": 1, "ingredients": [["ForbiddenBlock", 4], ["Torch", 1]]},
	{"result": "ForbiddenChair", "amount": 1, "ingredients": [["ForbiddenBlock", 4]]},
	{"result": "ForbiddenChandelier", "amount": 1, "ingredients": [["ForbiddenBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "ForbiddenChest", "amount": 1, "ingredients": [["ForbiddenBlock", 8], ["IronBar", 2]]},
	{"result": "ForbiddenClock", "amount": 1, "ingredients": [["ForbiddenBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "ForbiddenDoor", "amount": 1, "ingredients": [["ForbiddenBlock", 6]]},
	{"result": "ForbiddenDresser", "amount": 1, "ingredients": [["ForbiddenBlock", 16]]},
	{"result": "ForbiddenLamp", "amount": 1, "ingredients": [["Torch", 1], ["ForbiddenBlock", 3]]},
	{"result": "ForbiddenLantern", "amount": 1, "ingredients": [["ForbiddenBlock", 6], ["Torch", 1]]},
	{"result": "ForbiddenPiano", "amount": 1, "ingredients": [["ForbiddenBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "ForbiddenSink", "amount": 1, "ingredients": [["ForbiddenBlock", 6], ["WaterBucket", 1]]},
	{"result": "ForbiddenSofa", "amount": 1, "ingredients": [["ForbiddenBlock", 5], ["Silk", 2]]},
	{"result": "ForbiddenTable", "amount": 1, "ingredients": [["ForbiddenBlock", 8]]},
	{"result": "ForbiddenToilet", "amount": 1, "ingredients": [["ForbiddenBlock", 6]]},
	{"result": "ForbiddenWorkbench", "amount": 1, "ingredients": [["ForbiddenBlock", 10]]},
	{"result": "WaterBathtub", "amount": 1, "ingredients": [["WaterBlock", 14]]},
	{"result": "WaterBed", "amount": 1, "ingredients": [["WaterBlock", 15], ["Silk", 5]]},
	{"result": "WaterBookcase", "amount": 1, "ingredients": [["WaterBlock", 20], ["Book", 10]]},
	{"result": "WaterCandelabra", "amount": 1, "ingredients": [["WaterBlock", 5], ["Torch", 3]]},
	{"result": "WaterFurnitureCandle", "amount": 1, "ingredients": [["WaterBlock", 4], ["Torch", 1]]},
	{"result": "WaterChair", "amount": 1, "ingredients": [["WaterBlock", 4]]},
	{"result": "WaterChandelier", "amount": 1, "ingredients": [["WaterBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "WaterClock", "amount": 1, "ingredients": [["WaterBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "WaterDoor", "amount": 1, "ingredients": [["WaterBlock", 6]]},
	{"result": "WaterDresser", "amount": 1, "ingredients": [["WaterBlock", 16]]},
	{"result": "WaterLamp", "amount": 1, "ingredients": [["Torch", 1], ["WaterBlock", 3]]},
	{"result": "WaterLantern", "amount": 1, "ingredients": [["WaterBlock", 6], ["Torch", 1]]},
	{"result": "WaterPiano", "amount": 1, "ingredients": [["WaterBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "WaterSink", "amount": 1, "ingredients": [["WaterBlock", 6], ["WaterBucket", 1]]},
	{"result": "WaterSofa", "amount": 1, "ingredients": [["WaterBlock", 5], ["Silk", 2]]},
	{"result": "WaterTable", "amount": 1, "ingredients": [["WaterBlock", 8]]},
	{"result": "WaterToilet", "amount": 1, "ingredients": [["WaterBlock", 6]]},
	{"result": "WaterWorkbench", "amount": 1, "ingredients": [["WaterBlock", 10]]},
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


func test_remaining_furniture_set3_items_and_recipes() -> void:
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
