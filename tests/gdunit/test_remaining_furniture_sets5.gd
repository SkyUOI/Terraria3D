extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"CrimtaneBathtub": 5777,
	"CrimtaneBed": 5778,
	"CrimtaneBookcase": 5779,
	"CrimtaneCandelabra": 5780,
	"CrimtaneCandle": 5781,
	"CrimtaneChair": 5782,
	"CrimtaneChandelier": 5783,
	"CrimtaneChest": 5784,
	"CrimtaneClock": 5785,
	"CrimtaneDoor": 5786,
	"CrimtaneDresser": 5787,
	"CrimtaneLamp": 5788,
	"CrimtaneLantern": 5789,
	"CrimtanePiano": 5790,
	"CrimtaneSink": 5792,
	"CrimtaneSofa": 5793,
	"CrimtaneTable": 5794,
	"SnowBathtub": 5798,
	"SnowBed": 5799,
	"SnowBookcase": 5800,
	"SnowCandelabra": 5801,
	"SnowCandle": 5802,
	"SnowChair": 5803,
	"SnowChandelier": 5804,
	"SnowChest": 5805,
	"SnowClock": 5806,
	"SnowDoor": 5807,
	"SnowDresser": 5808,
	"SnowLamp": 5809,
	"SnowLantern": 5810,
	"SnowPiano": 5811,
	"SnowSink": 5813,
	"SnowSofa": 5814,
	"SnowTable": 5815,
	"MoonplateBathtub": 5975,
	"MoonplateBed": 5976,
	"MoonplateBookcase": 5977,
	"MoonplateCandelabra": 5978,
	"MoonplateCandle": 5979,
	"MoonplateChair": 5980,
	"MoonplateChandelier": 5981,
	"MoonplateChest": 5982,
	"MoonplateClock": 5983,
	"MoonplateDoor": 5984,
	"MoonplateDresser": 5985,
	"MoonplateLamp": 5986,
	"MoonplateLantern": 5987,
	"MoonplatePiano": 5988,
	"MoonplateSink": 5990,
	"MoonplateSofa": 5991,
	"MoonplateTable": 5992,
	"MoonplateToilet": 5993,
	"MoonplateWorkbench": 5994,
	"MoonplateBlock": 5996,
	"LibrarianBathtub": 5998,
	"LibrarianBed": 5999,
	"LibrarianBookcase": 6000,
	"LibrarianCandelabra": 6001,
	"LibrarianCandle": 6002,
	"LibrarianChair": 6003,
	"LibrarianChandelier": 6004,
	"LibrarianChest": 6005,
	"LibrarianClock": 6006,
	"LibrarianDoor": 6007,
	"LibrarianDresser": 6008,
	"LibrarianLamp": 6009,
	"LibrarianLantern": 6010,
	"LibrarianPiano": 6011,
	"LibrarianSink": 6013,
	"LibrarianSofa": 6014,
	"LibrarianTable": 6015,
	"LibrarianToilet": 6016,
	"LibrarianWorkbench": 6017,
	"LibrarianBlock": 6019,
	"SpikeBathtub": 6021,
	"SpikeBed": 6022,
	"SpikeBookcase": 6023,
	"SpikeCandelabra": 6024,
	"SpikeCandle": 6025,
	"SpikeChair": 6026,
	"SpikeChandelier": 6027,
	"SpikeChest": 6028,
	"SpikeClock": 6029,
	"SpikeDoor": 6030,
	"SpikeDresser": 6031,
	"SpikeLamp": 6032,
	"SpikeLantern": 6033,
	"SpikePiano": 6034,
	"SpikeSink": 6036,
	"SpikeSofa": 6037,
	"SpikeTable": 6038,
	"SpikeToilet": 6039,
	"SpikeWorkbench": 6040,
	"SpikeBlock": 6042,
	"BoulderBathtub": 6111,
	"BoulderBed": 6112,
	"BoulderBookcase": 6113,
	"BoulderCandelabra": 6114,
	"BoulderCandle": 6115,
	"BoulderChair": 6116,
	"BoulderChandelier": 6117,
	"BoulderChest": 6118,
	"BoulderClock": 6119,
	"BoulderDoor": 6120,
	"BoulderDresser": 6121,
	"BoulderLamp": 6122,
	"BoulderLantern": 6123,
	"BoulderPiano": 6124,
	"BoulderSink": 6126,
	"BoulderSofa": 6127,
	"BoulderTable": 6128,
	"BoulderToilet": 6129,
	"BoulderWorkbench": 6130,
	"BoulderBlock": 6132,
}

const RECIPES := [
	{"result": "CrimtaneBathtub", "amount": 1, "ingredients": [["CrimtaneBrick", 14]]},
	{"result": "CrimtaneBed", "amount": 1, "ingredients": [["CrimtaneBrick", 15], ["Silk", 5]]},
	{"result": "CrimtaneBookcase", "amount": 1, "ingredients": [["CrimtaneBrick", 20], ["Book", 10]]},
	{"result": "CrimtaneCandelabra", "amount": 1, "ingredients": [["CrimtaneBrick", 5], ["Torch", 3]]},
	{"result": "CrimtaneCandle", "amount": 1, "ingredients": [["CrimtaneBrick", 4], ["Torch", 1]]},
	{"result": "CrimtaneChair", "amount": 1, "ingredients": [["CrimtaneBrick", 4]]},
	{"result": "CrimtaneChandelier", "amount": 1, "ingredients": [["CrimtaneBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "CrimtaneChest", "amount": 1, "ingredients": [["CrimtaneBrick", 8], ["IronBar", 2]]},
	{"result": "CrimtaneClock", "amount": 1, "ingredients": [["CrimtaneBrick", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "CrimtaneDoor", "amount": 1, "ingredients": [["CrimtaneBrick", 6]]},
	{"result": "CrimtaneDresser", "amount": 1, "ingredients": [["CrimtaneBrick", 16]]},
	{"result": "CrimtaneLamp", "amount": 1, "ingredients": [["Torch", 1], ["CrimtaneBrick", 3]]},
	{"result": "CrimtaneLantern", "amount": 1, "ingredients": [["CrimtaneBrick", 6], ["Torch", 1]]},
	{"result": "CrimtanePiano", "amount": 1, "ingredients": [["CrimtaneBrick", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "CrimtaneSink", "amount": 1, "ingredients": [["CrimtaneBrick", 6], ["WaterBucket", 1]]},
	{"result": "CrimtaneSofa", "amount": 1, "ingredients": [["CrimtaneBrick", 5], ["Silk", 2]]},
	{"result": "CrimtaneTable", "amount": 1, "ingredients": [["CrimtaneBrick", 8]]},
	{"result": "SnowBathtub", "amount": 1, "ingredients": [["SnowBlock", 14]]},
	{"result": "SnowBed", "amount": 1, "ingredients": [["SnowBlock", 15], ["Silk", 5]]},
	{"result": "SnowBookcase", "amount": 1, "ingredients": [["SnowBlock", 20], ["Book", 10]]},
	{"result": "SnowCandelabra", "amount": 1, "ingredients": [["SnowBlock", 5], ["Torch", 3]]},
	{"result": "SnowCandle", "amount": 1, "ingredients": [["SnowBlock", 4], ["Torch", 1]]},
	{"result": "SnowChair", "amount": 1, "ingredients": [["SnowBlock", 4]]},
	{"result": "SnowChandelier", "amount": 1, "ingredients": [["SnowBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "SnowChest", "amount": 1, "ingredients": [["SnowBlock", 8], ["IronBar", 2]]},
	{"result": "SnowClock", "amount": 1, "ingredients": [["SnowBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "SnowDoor", "amount": 1, "ingredients": [["SnowBlock", 6]]},
	{"result": "SnowDresser", "amount": 1, "ingredients": [["SnowBlock", 16]]},
	{"result": "SnowLamp", "amount": 1, "ingredients": [["Torch", 1], ["SnowBlock", 3]]},
	{"result": "SnowLantern", "amount": 1, "ingredients": [["SnowBlock", 6], ["Torch", 1]]},
	{"result": "SnowPiano", "amount": 1, "ingredients": [["SnowBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "SnowSink", "amount": 1, "ingredients": [["SnowBlock", 6], ["WaterBucket", 1]]},
	{"result": "SnowSofa", "amount": 1, "ingredients": [["SnowBlock", 5], ["Silk", 2]]},
	{"result": "SnowTable", "amount": 1, "ingredients": [["SnowBlock", 8]]},
	{"result": "MoonplateBathtub", "amount": 1, "ingredients": [["MoonplateBlock", 14]]},
	{"result": "MoonplateBed", "amount": 1, "ingredients": [["MoonplateBlock", 15], ["Silk", 5]]},
	{"result": "MoonplateBookcase", "amount": 1, "ingredients": [["MoonplateBlock", 20], ["Book", 10]]},
	{"result": "MoonplateCandelabra", "amount": 1, "ingredients": [["MoonplateBlock", 5], ["Torch", 3]]},
	{"result": "MoonplateCandle", "amount": 1, "ingredients": [["MoonplateBlock", 4], ["Torch", 1]]},
	{"result": "MoonplateChair", "amount": 1, "ingredients": [["MoonplateBlock", 4]]},
	{"result": "MoonplateChandelier", "amount": 1, "ingredients": [["MoonplateBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "MoonplateChest", "amount": 1, "ingredients": [["MoonplateBlock", 8], ["IronBar", 2]]},
	{"result": "MoonplateClock", "amount": 1, "ingredients": [["MoonplateBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "MoonplateDoor", "amount": 1, "ingredients": [["MoonplateBlock", 6]]},
	{"result": "MoonplateDresser", "amount": 1, "ingredients": [["MoonplateBlock", 16]]},
	{"result": "MoonplateLamp", "amount": 1, "ingredients": [["Torch", 1], ["MoonplateBlock", 3]]},
	{"result": "MoonplateLantern", "amount": 1, "ingredients": [["MoonplateBlock", 6], ["Torch", 1]]},
	{"result": "MoonplatePiano", "amount": 1, "ingredients": [["MoonplateBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "MoonplateSink", "amount": 1, "ingredients": [["MoonplateBlock", 6], ["WaterBucket", 1]]},
	{"result": "MoonplateSofa", "amount": 1, "ingredients": [["MoonplateBlock", 5], ["Silk", 2]]},
	{"result": "MoonplateTable", "amount": 1, "ingredients": [["MoonplateBlock", 8]]},
	{"result": "MoonplateToilet", "amount": 1, "ingredients": [["MoonplateBlock", 6]]},
	{"result": "MoonplateWorkbench", "amount": 1, "ingredients": [["MoonplateBlock", 10]]},
	{"result": "LibrarianBathtub", "amount": 1, "ingredients": [["LibrarianBlock", 14]]},
	{"result": "LibrarianBed", "amount": 1, "ingredients": [["LibrarianBlock", 15], ["Silk", 5]]},
	{"result": "LibrarianBookcase", "amount": 1, "ingredients": [["LibrarianBlock", 20], ["Book", 10]]},
	{"result": "LibrarianCandelabra", "amount": 1, "ingredients": [["LibrarianBlock", 5], ["Torch", 3]]},
	{"result": "LibrarianCandle", "amount": 1, "ingredients": [["LibrarianBlock", 4], ["Torch", 1]]},
	{"result": "LibrarianChair", "amount": 1, "ingredients": [["LibrarianBlock", 4]]},
	{"result": "LibrarianChandelier", "amount": 1, "ingredients": [["LibrarianBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "LibrarianChest", "amount": 1, "ingredients": [["LibrarianBlock", 8], ["IronBar", 2]]},
	{"result": "LibrarianClock", "amount": 1, "ingredients": [["LibrarianBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "LibrarianDoor", "amount": 1, "ingredients": [["LibrarianBlock", 6]]},
	{"result": "LibrarianDresser", "amount": 1, "ingredients": [["LibrarianBlock", 16]]},
	{"result": "LibrarianLamp", "amount": 1, "ingredients": [["Torch", 1], ["LibrarianBlock", 3]]},
	{"result": "LibrarianLantern", "amount": 1, "ingredients": [["LibrarianBlock", 6], ["Torch", 1]]},
	{"result": "LibrarianPiano", "amount": 1, "ingredients": [["LibrarianBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "LibrarianSink", "amount": 1, "ingredients": [["LibrarianBlock", 6], ["WaterBucket", 1]]},
	{"result": "LibrarianSofa", "amount": 1, "ingredients": [["LibrarianBlock", 5], ["Silk", 2]]},
	{"result": "LibrarianTable", "amount": 1, "ingredients": [["LibrarianBlock", 8]]},
	{"result": "LibrarianToilet", "amount": 1, "ingredients": [["LibrarianBlock", 6]]},
	{"result": "LibrarianWorkbench", "amount": 1, "ingredients": [["LibrarianBlock", 10]]},
	{"result": "SpikeBathtub", "amount": 1, "ingredients": [["SpikeBlock", 14]]},
	{"result": "SpikeBed", "amount": 1, "ingredients": [["SpikeBlock", 15], ["Silk", 5]]},
	{"result": "SpikeBookcase", "amount": 1, "ingredients": [["SpikeBlock", 20], ["Book", 10]]},
	{"result": "SpikeCandelabra", "amount": 1, "ingredients": [["SpikeBlock", 5], ["Torch", 3]]},
	{"result": "SpikeCandle", "amount": 1, "ingredients": [["SpikeBlock", 4], ["Torch", 1]]},
	{"result": "SpikeChair", "amount": 1, "ingredients": [["SpikeBlock", 4]]},
	{"result": "SpikeChandelier", "amount": 1, "ingredients": [["SpikeBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "SpikeChest", "amount": 1, "ingredients": [["SpikeBlock", 8], ["IronBar", 2]]},
	{"result": "SpikeClock", "amount": 1, "ingredients": [["SpikeBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "SpikeDoor", "amount": 1, "ingredients": [["SpikeBlock", 6]]},
	{"result": "SpikeDresser", "amount": 1, "ingredients": [["SpikeBlock", 16]]},
	{"result": "SpikeLamp", "amount": 1, "ingredients": [["Torch", 1], ["SpikeBlock", 3]]},
	{"result": "SpikeLantern", "amount": 1, "ingredients": [["SpikeBlock", 6], ["Torch", 1]]},
	{"result": "SpikePiano", "amount": 1, "ingredients": [["SpikeBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "SpikeSink", "amount": 1, "ingredients": [["SpikeBlock", 6], ["WaterBucket", 1]]},
	{"result": "SpikeSofa", "amount": 1, "ingredients": [["SpikeBlock", 5], ["Silk", 2]]},
	{"result": "SpikeTable", "amount": 1, "ingredients": [["SpikeBlock", 8]]},
	{"result": "SpikeToilet", "amount": 1, "ingredients": [["SpikeBlock", 6]]},
	{"result": "SpikeWorkbench", "amount": 1, "ingredients": [["SpikeBlock", 10]]},
	{"result": "BoulderBathtub", "amount": 1, "ingredients": [["BoulderBlock", 14]]},
	{"result": "BoulderBed", "amount": 1, "ingredients": [["BoulderBlock", 15], ["Silk", 5]]},
	{"result": "BoulderBookcase", "amount": 1, "ingredients": [["BoulderBlock", 20], ["Book", 10]]},
	{"result": "BoulderCandelabra", "amount": 1, "ingredients": [["BoulderBlock", 5], ["Torch", 3]]},
	{"result": "BoulderCandle", "amount": 1, "ingredients": [["BoulderBlock", 4], ["Torch", 1]]},
	{"result": "BoulderChair", "amount": 1, "ingredients": [["BoulderBlock", 4]]},
	{"result": "BoulderChandelier", "amount": 1, "ingredients": [["BoulderBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "BoulderChest", "amount": 1, "ingredients": [["BoulderBlock", 8], ["IronBar", 2]]},
	{"result": "BoulderClock", "amount": 1, "ingredients": [["BoulderBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "BoulderDoor", "amount": 1, "ingredients": [["BoulderBlock", 6]]},
	{"result": "BoulderDresser", "amount": 1, "ingredients": [["BoulderBlock", 16]]},
	{"result": "BoulderLamp", "amount": 1, "ingredients": [["Torch", 1], ["BoulderBlock", 3]]},
	{"result": "BoulderLantern", "amount": 1, "ingredients": [["BoulderBlock", 6], ["Torch", 1]]},
	{"result": "BoulderPiano", "amount": 1, "ingredients": [["BoulderBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "BoulderSink", "amount": 1, "ingredients": [["BoulderBlock", 6], ["WaterBucket", 1]]},
	{"result": "BoulderSofa", "amount": 1, "ingredients": [["BoulderBlock", 5], ["Silk", 2]]},
	{"result": "BoulderTable", "amount": 1, "ingredients": [["BoulderBlock", 8]]},
	{"result": "BoulderToilet", "amount": 1, "ingredients": [["BoulderBlock", 6]]},
	{"result": "BoulderWorkbench", "amount": 1, "ingredients": [["BoulderBlock", 10]]},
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


func test_remaining_furniture_batch5_items_and_recipes() -> void:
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
