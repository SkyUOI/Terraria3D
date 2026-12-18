extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"FlinxFurBathtub": 5819,
	"FlinxFurBed": 5820,
	"FlinxFurBookcase": 5821,
	"FlinxFurCandelabra": 5822,
	"FlinxFurCandle": 5823,
	"FlinxFurChair": 5824,
	"FlinxFurChandelier": 5825,
	"FlinxFurChest": 5826,
	"FlinxFurClock": 5827,
	"FlinxFurDoor": 5828,
	"FlinxFurDresser": 5829,
	"FlinxFurLamp": 5830,
	"FlinxFurLantern": 5831,
	"FlinxFurPiano": 5832,
	"FlinxFurSink": 5834,
	"FlinxFurSofa": 5835,
	"FlinxFurTable": 5836,
	"FlinxFurToilet": 5837,
	"FlinxFurWorkbench": 5838,
	"EasterBathtub": 5858,
	"EasterBed": 5859,
	"EasterBookcase": 5860,
	"EasterCandelabra": 5861,
	"EasterCandle": 5862,
	"EasterChair": 5863,
	"EasterChandelier": 5864,
	"EasterChest": 5865,
	"EasterClock": 5866,
	"EasterDoor": 5867,
	"EasterDresser": 5868,
	"EasterLamp": 5869,
	"EasterLantern": 5870,
	"EasterPiano": 5871,
	"EasterSink": 5873,
	"EasterSofa": 5874,
	"EasterTable": 5875,
	"EasterToilet": 5876,
	"EasterWorkbench": 5877,
	"JellyfishBathtub": 5898,
	"JellyfishBed": 5899,
	"JellyfishBookcase": 5900,
	"JellyfishCandelabra": 5901,
	"JellyfishCandle": 5902,
	"JellyfishChair": 5903,
	"JellyfishChandelier": 5904,
	"JellyfishChest": 5905,
	"JellyfishClock": 5906,
	"JellyfishDoor": 5907,
	"JellyfishDresser": 5908,
	"JellyfishLamp": 5909,
	"JellyfishLantern": 5910,
	"JellyfishPiano": 5911,
	"JellyfishSink": 5913,
	"JellyfishSofa": 5914,
	"JellyfishTable": 5915,
	"JellyfishToilet": 5916,
	"JellyfishWorkbench": 5917,
	"EasterBlock": 5920,
	"FlinxFurBlock": 5924,
	"JellyfishBlock": 5926,
	"HarpyBathtub": 5932,
	"HarpyBed": 5933,
	"HarpyBookcase": 5934,
	"HarpyCandelabra": 5935,
	"HarpyCandle": 5936,
	"HarpyChair": 5937,
	"HarpyChandelier": 5938,
	"HarpyChest": 5939,
	"HarpyClock": 5940,
	"HarpyDoor": 5941,
	"HarpyDresser": 5942,
	"HarpyLamp": 5943,
	"HarpyLantern": 5944,
	"HarpyPiano": 5945,
	"HarpySink": 5947,
	"HarpySofa": 5948,
	"HarpyTable": 5949,
	"HarpyToilet": 5950,
	"HarpyWorkbench": 5951,
	"HarpyBlock": 5953,
}

const RECIPES := [
	{"result": "FlinxFurBathtub", "amount": 1, "ingredients": [["FlinxFurBlock", 14]]},
	{"result": "FlinxFurBed", "amount": 1, "ingredients": [["FlinxFurBlock", 15], ["Silk", 5]]},
	{"result": "FlinxFurBookcase", "amount": 1, "ingredients": [["FlinxFurBlock", 20], ["Book", 10]]},
	{"result": "FlinxFurCandelabra", "amount": 1, "ingredients": [["FlinxFurBlock", 5], ["Torch", 3]]},
	{"result": "FlinxFurCandle", "amount": 1, "ingredients": [["FlinxFurBlock", 4], ["Torch", 1]]},
	{"result": "FlinxFurChair", "amount": 1, "ingredients": [["FlinxFurBlock", 4]]},
	{"result": "FlinxFurChandelier", "amount": 1, "ingredients": [["FlinxFurBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "FlinxFurChest", "amount": 1, "ingredients": [["FlinxFurBlock", 8], ["IronBar", 2]]},
	{"result": "FlinxFurClock", "amount": 1, "ingredients": [["FlinxFurBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "FlinxFurDoor", "amount": 1, "ingredients": [["FlinxFurBlock", 6]]},
	{"result": "FlinxFurDresser", "amount": 1, "ingredients": [["FlinxFurBlock", 16]]},
	{"result": "FlinxFurLamp", "amount": 1, "ingredients": [["Torch", 1], ["FlinxFurBlock", 3]]},
	{"result": "FlinxFurLantern", "amount": 1, "ingredients": [["FlinxFurBlock", 6], ["Torch", 1]]},
	{"result": "FlinxFurPiano", "amount": 1, "ingredients": [["FlinxFurBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "FlinxFurSink", "amount": 1, "ingredients": [["FlinxFurBlock", 6], ["WaterBucket", 1]]},
	{"result": "FlinxFurSofa", "amount": 1, "ingredients": [["FlinxFurBlock", 5], ["Silk", 2]]},
	{"result": "FlinxFurTable", "amount": 1, "ingredients": [["FlinxFurBlock", 8]]},
	{"result": "FlinxFurToilet", "amount": 1, "ingredients": [["FlinxFurBlock", 6]]},
	{"result": "FlinxFurWorkbench", "amount": 1, "ingredients": [["FlinxFurBlock", 10]]},
	{"result": "EasterBathtub", "amount": 1, "ingredients": [["EasterBlock", 14]]},
	{"result": "EasterBed", "amount": 1, "ingredients": [["EasterBlock", 15], ["Silk", 5]]},
	{"result": "EasterBookcase", "amount": 1, "ingredients": [["EasterBlock", 20], ["Book", 10]]},
	{"result": "EasterCandelabra", "amount": 1, "ingredients": [["EasterBlock", 5], ["Torch", 3]]},
	{"result": "EasterCandle", "amount": 1, "ingredients": [["EasterBlock", 4], ["Torch", 1]]},
	{"result": "EasterChair", "amount": 1, "ingredients": [["EasterBlock", 4]]},
	{"result": "EasterChandelier", "amount": 1, "ingredients": [["EasterBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "EasterChest", "amount": 1, "ingredients": [["EasterBlock", 8], ["IronBar", 2]]},
	{"result": "EasterClock", "amount": 1, "ingredients": [["EasterBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "EasterDoor", "amount": 1, "ingredients": [["EasterBlock", 6]]},
	{"result": "EasterDresser", "amount": 1, "ingredients": [["EasterBlock", 16]]},
	{"result": "EasterLamp", "amount": 1, "ingredients": [["Torch", 1], ["EasterBlock", 3]]},
	{"result": "EasterLantern", "amount": 1, "ingredients": [["EasterBlock", 6], ["Torch", 1]]},
	{"result": "EasterPiano", "amount": 1, "ingredients": [["EasterBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "EasterSink", "amount": 1, "ingredients": [["EasterBlock", 6], ["WaterBucket", 1]]},
	{"result": "EasterSofa", "amount": 1, "ingredients": [["EasterBlock", 5], ["Silk", 2]]},
	{"result": "EasterTable", "amount": 1, "ingredients": [["EasterBlock", 8]]},
	{"result": "EasterToilet", "amount": 1, "ingredients": [["EasterBlock", 6]]},
	{"result": "EasterWorkbench", "amount": 1, "ingredients": [["EasterBlock", 10]]},
	{"result": "JellyfishBathtub", "amount": 1, "ingredients": [["JellyfishBlock", 14]]},
	{"result": "JellyfishBed", "amount": 1, "ingredients": [["JellyfishBlock", 15], ["Silk", 5]]},
	{"result": "JellyfishBookcase", "amount": 1, "ingredients": [["JellyfishBlock", 20], ["Book", 10]]},
	{"result": "JellyfishCandelabra", "amount": 1, "ingredients": [["JellyfishBlock", 5], ["Torch", 3]]},
	{"result": "JellyfishCandle", "amount": 1, "ingredients": [["JellyfishBlock", 4], ["Torch", 1]]},
	{"result": "JellyfishChair", "amount": 1, "ingredients": [["JellyfishBlock", 4]]},
	{"result": "JellyfishChandelier", "amount": 1, "ingredients": [["JellyfishBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "JellyfishChest", "amount": 1, "ingredients": [["JellyfishBlock", 8], ["IronBar", 2]]},
	{"result": "JellyfishClock", "amount": 1, "ingredients": [["JellyfishBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "JellyfishDoor", "amount": 1, "ingredients": [["JellyfishBlock", 6]]},
	{"result": "JellyfishDresser", "amount": 1, "ingredients": [["JellyfishBlock", 16]]},
	{"result": "JellyfishLamp", "amount": 1, "ingredients": [["Torch", 1], ["JellyfishBlock", 3]]},
	{"result": "JellyfishLantern", "amount": 1, "ingredients": [["JellyfishBlock", 6], ["Torch", 1]]},
	{"result": "JellyfishPiano", "amount": 1, "ingredients": [["JellyfishBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "JellyfishSink", "amount": 1, "ingredients": [["JellyfishBlock", 6], ["WaterBucket", 1]]},
	{"result": "JellyfishSofa", "amount": 1, "ingredients": [["JellyfishBlock", 5], ["Silk", 2]]},
	{"result": "JellyfishTable", "amount": 1, "ingredients": [["JellyfishBlock", 8]]},
	{"result": "JellyfishToilet", "amount": 1, "ingredients": [["JellyfishBlock", 6]]},
	{"result": "JellyfishWorkbench", "amount": 1, "ingredients": [["JellyfishBlock", 10]]},
	{"result": "HarpyBathtub", "amount": 1, "ingredients": [["HarpyBlock", 14]]},
	{"result": "HarpyBed", "amount": 1, "ingredients": [["HarpyBlock", 15], ["Silk", 5]]},
	{"result": "HarpyBookcase", "amount": 1, "ingredients": [["HarpyBlock", 20], ["Book", 10]]},
	{"result": "HarpyCandelabra", "amount": 1, "ingredients": [["HarpyBlock", 5], ["Torch", 3]]},
	{"result": "HarpyCandle", "amount": 1, "ingredients": [["HarpyBlock", 4], ["Torch", 1]]},
	{"result": "HarpyChair", "amount": 1, "ingredients": [["HarpyBlock", 4]]},
	{"result": "HarpyChandelier", "amount": 1, "ingredients": [["HarpyBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "HarpyChest", "amount": 1, "ingredients": [["HarpyBlock", 8], ["IronBar", 2]]},
	{"result": "HarpyClock", "amount": 1, "ingredients": [["HarpyBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "HarpyDoor", "amount": 1, "ingredients": [["HarpyBlock", 6]]},
	{"result": "HarpyDresser", "amount": 1, "ingredients": [["HarpyBlock", 16]]},
	{"result": "HarpyLamp", "amount": 1, "ingredients": [["Torch", 1], ["HarpyBlock", 3]]},
	{"result": "HarpyLantern", "amount": 1, "ingredients": [["HarpyBlock", 6], ["Torch", 1]]},
	{"result": "HarpyPiano", "amount": 1, "ingredients": [["HarpyBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "HarpySink", "amount": 1, "ingredients": [["HarpyBlock", 6], ["WaterBucket", 1]]},
	{"result": "HarpySofa", "amount": 1, "ingredients": [["HarpyBlock", 5], ["Silk", 2]]},
	{"result": "HarpyTable", "amount": 1, "ingredients": [["HarpyBlock", 8]]},
	{"result": "HarpyToilet", "amount": 1, "ingredients": [["HarpyBlock", 6]]},
	{"result": "HarpyWorkbench", "amount": 1, "ingredients": [["HarpyBlock", 10]]},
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


func test_remaining_furniture_batch4_items_and_recipes() -> void:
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
