extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Book": 149,
	"SolarBathtub": 4145,
	"SolarBed": 4146,
	"SolarBookcase": 4147,
	"SolarDresser": 4148,
	"SolarCandelabra": 4149,
	"SolarCandle": 4150,
	"SolarChair": 4151,
	"SolarChandelier": 4152,
	"SolarChest": 4153,
	"SolarClock": 4154,
	"SolarDoor": 4155,
	"SolarLamp": 4156,
	"SolarLantern": 4157,
	"SolarPiano": 4158,
	"SolarSink": 4160,
	"SolarSofa": 4161,
	"SolarTable": 4162,
	"VortexBathtub": 4166,
	"VortexBed": 4167,
	"VortexBookcase": 4168,
	"VortexDresser": 4169,
	"VortexCandelabra": 4170,
	"VortexCandle": 4171,
	"VortexChair": 4172,
	"VortexChandelier": 4173,
	"VortexChest": 4174,
	"VortexClock": 4175,
	"VortexDoor": 4176,
	"VortexLamp": 4177,
	"VortexLantern": 4178,
	"VortexPiano": 4179,
	"VortexSink": 4181,
	"VortexSofa": 4182,
	"VortexTable": 4183,
	"NebulaBathtub": 4187,
	"NebulaBed": 4188,
	"NebulaBookcase": 4189,
	"NebulaDresser": 4190,
	"NebulaCandelabra": 4191,
	"NebulaCandle": 4192,
	"NebulaChair": 4193,
	"NebulaChandelier": 4194,
	"NebulaChest": 4195,
	"NebulaClock": 4196,
	"NebulaDoor": 4197,
	"NebulaLamp": 4198,
	"NebulaLantern": 4199,
	"NebulaPiano": 4200,
	"NebulaSink": 4202,
	"NebulaSofa": 4203,
	"NebulaTable": 4204,
	"StardustBathtub": 4208,
	"StardustBed": 4209,
	"StardustBookcase": 4210,
	"StardustDresser": 4211,
	"StardustCandelabra": 4212,
	"StardustCandle": 4213,
	"StardustChair": 4214,
	"StardustChandelier": 4215,
	"StardustChest": 4216,
	"StardustClock": 4217,
	"StardustDoor": 4218,
	"StardustLamp": 4219,
	"StardustLantern": 4220,
	"StardustPiano": 4221,
	"StardustSink": 4223,
	"StardustSofa": 4224,
	"StardustTable": 4225,
	"SolarBrickWall": 4233,
	"VortexBrickWall": 4234,
	"NebulaBrickWall": 4235,
	"StardustBrickWall": 4236,
	"DesertChest": 4267,
	"SandstoneBathtub": 4298,
	"SandstoneBed": 4299,
	"SandstoneBookcase": 4300,
	"SandstoneDresser": 4301,
	"SandstoneCandelabra": 4302,
	"SandstoneCandle": 4303,
	"SandstoneChair": 4304,
	"SandstoneChandelier": 4305,
	"SandstoneClock": 4306,
	"SandstoneDoor": 4307,
	"SandstoneLamp": 4308,
	"SandstoneLantern": 4309,
	"SandstonePiano": 4310,
	"SandstoneSink": 4312,
	"SandstoneSofa": 4313,
	"SandstoneTable": 4314,
	"BambooBathtub": 4566,
	"BambooBed": 4567,
	"BambooBookcase": 4568,
	"BambooDresser": 4569,
	"BambooCandelabra": 4570,
	"BambooCandle": 4571,
	"BambooChair": 4572,
	"BambooChandelier": 4573,
	"BambooChest": 4574,
	"BambooClock": 4575,
	"BambooDoor": 4576,
	"BambooLamp": 4577,
	"BambooLantern": 4578,
	"BambooPiano": 4579,
	"BambooSink": 4581,
	"BambooSofa": 4582,
	"BambooTable": 4583,
	"SandstoneColumn": 4720,
}

const RECIPES := [
	{"result": "SolarBathtub", "amount": 1, "ingredients": [["SolarBrick", 14]]},
	{"result": "SolarBed", "amount": 1, "ingredients": [["SolarBrick", 15], ["Silk", 5]]},
	{"result": "SolarBookcase", "amount": 1, "ingredients": [["SolarBrick", 20], ["Book", 10]]},
	{"result": "SolarDresser", "amount": 1, "ingredients": [["SolarBrick", 16]]},
	{"result": "SolarCandelabra", "amount": 1, "ingredients": [["SolarBrick", 5], ["Torch", 3]]},
	{"result": "SolarCandle", "amount": 1, "ingredients": [["SolarBrick", 4], ["Torch", 1]]},
	{"result": "SolarChair", "amount": 1, "ingredients": [["SolarBrick", 4]]},
	{"result": "SolarChandelier", "amount": 1, "ingredients": [["SolarBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "SolarChest", "amount": 1, "ingredients": [["SolarBrick", 8], ["IronBar", 2]]},
	{"result": "SolarClock", "amount": 1, "ingredients": [["SolarBrick", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "SolarDoor", "amount": 1, "ingredients": [["SolarBrick", 6]]},
	{"result": "SolarLamp", "amount": 1, "ingredients": [["Torch", 1], ["SolarBrick", 3]]},
	{"result": "SolarLantern", "amount": 1, "ingredients": [["SolarBrick", 6], ["Torch", 1]]},
	{"result": "SolarPiano", "amount": 1, "ingredients": [["SolarBrick", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "SolarSink", "amount": 1, "ingredients": [["SolarBrick", 6], ["WaterBucket", 1]]},
	{"result": "SolarSofa", "amount": 1, "ingredients": [["SolarBrick", 5], ["Silk", 2]]},
	{"result": "SolarTable", "amount": 1, "ingredients": [["SolarBrick", 8]]},
	{"result": "VortexBathtub", "amount": 1, "ingredients": [["VortexBrick", 14]]},
	{"result": "VortexBed", "amount": 1, "ingredients": [["VortexBrick", 15], ["Silk", 5]]},
	{"result": "VortexBookcase", "amount": 1, "ingredients": [["VortexBrick", 20], ["Book", 10]]},
	{"result": "VortexDresser", "amount": 1, "ingredients": [["VortexBrick", 16]]},
	{"result": "VortexCandelabra", "amount": 1, "ingredients": [["VortexBrick", 5], ["Torch", 3]]},
	{"result": "VortexCandle", "amount": 1, "ingredients": [["VortexBrick", 4], ["Torch", 1]]},
	{"result": "VortexChair", "amount": 1, "ingredients": [["VortexBrick", 4]]},
	{"result": "VortexChandelier", "amount": 1, "ingredients": [["VortexBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "VortexChest", "amount": 1, "ingredients": [["VortexBrick", 8], ["IronBar", 2]]},
	{"result": "VortexClock", "amount": 1, "ingredients": [["VortexBrick", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "VortexDoor", "amount": 1, "ingredients": [["VortexBrick", 6]]},
	{"result": "VortexLamp", "amount": 1, "ingredients": [["Torch", 1], ["VortexBrick", 3]]},
	{"result": "VortexLantern", "amount": 1, "ingredients": [["VortexBrick", 6], ["Torch", 1]]},
	{"result": "VortexPiano", "amount": 1, "ingredients": [["VortexBrick", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "VortexSink", "amount": 1, "ingredients": [["VortexBrick", 6], ["WaterBucket", 1]]},
	{"result": "VortexSofa", "amount": 1, "ingredients": [["VortexBrick", 5], ["Silk", 2]]},
	{"result": "VortexTable", "amount": 1, "ingredients": [["VortexBrick", 8]]},
	{"result": "NebulaBathtub", "amount": 1, "ingredients": [["NebulaBrick", 14]]},
	{"result": "NebulaBed", "amount": 1, "ingredients": [["NebulaBrick", 15], ["Silk", 5]]},
	{"result": "NebulaBookcase", "amount": 1, "ingredients": [["NebulaBrick", 20], ["Book", 10]]},
	{"result": "NebulaDresser", "amount": 1, "ingredients": [["NebulaBrick", 16]]},
	{"result": "NebulaCandelabra", "amount": 1, "ingredients": [["NebulaBrick", 5], ["Torch", 3]]},
	{"result": "NebulaCandle", "amount": 1, "ingredients": [["NebulaBrick", 4], ["Torch", 1]]},
	{"result": "NebulaChair", "amount": 1, "ingredients": [["NebulaBrick", 4]]},
	{"result": "NebulaChandelier", "amount": 1, "ingredients": [["NebulaBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "NebulaChest", "amount": 1, "ingredients": [["NebulaBrick", 8], ["IronBar", 2]]},
	{"result": "NebulaClock", "amount": 1, "ingredients": [["NebulaBrick", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "NebulaDoor", "amount": 1, "ingredients": [["NebulaBrick", 6]]},
	{"result": "NebulaLamp", "amount": 1, "ingredients": [["Torch", 1], ["NebulaBrick", 3]]},
	{"result": "NebulaLantern", "amount": 1, "ingredients": [["NebulaBrick", 6], ["Torch", 1]]},
	{"result": "NebulaPiano", "amount": 1, "ingredients": [["NebulaBrick", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "NebulaSink", "amount": 1, "ingredients": [["NebulaBrick", 6], ["WaterBucket", 1]]},
	{"result": "NebulaSofa", "amount": 1, "ingredients": [["NebulaBrick", 5], ["Silk", 2]]},
	{"result": "NebulaTable", "amount": 1, "ingredients": [["NebulaBrick", 8]]},
	{"result": "StardustBathtub", "amount": 1, "ingredients": [["StardustBrick", 14]]},
	{"result": "StardustBed", "amount": 1, "ingredients": [["StardustBrick", 15], ["Silk", 5]]},
	{"result": "StardustBookcase", "amount": 1, "ingredients": [["StardustBrick", 20], ["Book", 10]]},
	{"result": "StardustDresser", "amount": 1, "ingredients": [["StardustBrick", 16]]},
	{"result": "StardustCandelabra", "amount": 1, "ingredients": [["StardustBrick", 5], ["Torch", 3]]},
	{"result": "StardustCandle", "amount": 1, "ingredients": [["StardustBrick", 4], ["Torch", 1]]},
	{"result": "StardustChair", "amount": 1, "ingredients": [["StardustBrick", 4]]},
	{"result": "StardustChandelier", "amount": 1, "ingredients": [["StardustBrick", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "StardustChest", "amount": 1, "ingredients": [["StardustBrick", 8], ["IronBar", 2]]},
	{"result": "StardustClock", "amount": 1, "ingredients": [["StardustBrick", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "StardustDoor", "amount": 1, "ingredients": [["StardustBrick", 6]]},
	{"result": "StardustLamp", "amount": 1, "ingredients": [["Torch", 1], ["StardustBrick", 3]]},
	{"result": "StardustLantern", "amount": 1, "ingredients": [["StardustBrick", 6], ["Torch", 1]]},
	{"result": "StardustPiano", "amount": 1, "ingredients": [["StardustBrick", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "StardustSink", "amount": 1, "ingredients": [["StardustBrick", 6], ["WaterBucket", 1]]},
	{"result": "StardustSofa", "amount": 1, "ingredients": [["StardustBrick", 5], ["Silk", 2]]},
	{"result": "StardustTable", "amount": 1, "ingredients": [["StardustBrick", 8]]},
	{"result": "SolarBrickWall", "amount": 4, "ingredients": [["SolarBrick", 1]]},
	{"result": "VortexBrickWall", "amount": 4, "ingredients": [["VortexBrick", 1]]},
	{"result": "NebulaBrickWall", "amount": 4, "ingredients": [["NebulaBrick", 1]]},
	{"result": "StardustBrickWall", "amount": 4, "ingredients": [["StardustBrick", 1]]},
	{"result": "DesertChest", "amount": 1, "ingredients": [["SmoothSandstone", 8], ["IronBar", 2]]},
	{"result": "SandstoneBathtub", "amount": 1, "ingredients": [["SmoothSandstone", 14]]},
	{"result": "SandstoneBed", "amount": 1, "ingredients": [["SmoothSandstone", 15], ["Silk", 5]]},
	{"result": "SandstoneBookcase", "amount": 1, "ingredients": [["SmoothSandstone", 20], ["Book", 10]]},
	{"result": "SandstoneDresser", "amount": 1, "ingredients": [["SmoothSandstone", 16]]},
	{"result": "SandstoneCandelabra", "amount": 1, "ingredients": [["SmoothSandstone", 5], ["Torch", 3]]},
	{"result": "SandstoneCandle", "amount": 1, "ingredients": [["SmoothSandstone", 4], ["Torch", 1]]},
	{"result": "SandstoneChair", "amount": 1, "ingredients": [["SmoothSandstone", 4]]},
	{"result": "SandstoneChandelier", "amount": 1, "ingredients": [["SmoothSandstone", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "SandstoneClock", "amount": 1, "ingredients": [["SmoothSandstone", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "SandstoneDoor", "amount": 1, "ingredients": [["SmoothSandstone", 6]]},
	{"result": "SandstoneLamp", "amount": 1, "ingredients": [["Torch", 1], ["SmoothSandstone", 3]]},
	{"result": "SandstoneLantern", "amount": 1, "ingredients": [["SmoothSandstone", 6], ["Torch", 1]]},
	{"result": "SandstonePiano", "amount": 1, "ingredients": [["SmoothSandstone", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "SandstoneSink", "amount": 1, "ingredients": [["SmoothSandstone", 6], ["WaterBucket", 1]]},
	{"result": "SandstoneSofa", "amount": 1, "ingredients": [["SmoothSandstone", 5], ["Silk", 2]]},
	{"result": "SandstoneTable", "amount": 1, "ingredients": [["SmoothSandstone", 8]]},
	{"result": "BambooBathtub", "amount": 1, "ingredients": [["BambooBlock", 14]]},
	{"result": "BambooBed", "amount": 1, "ingredients": [["BambooBlock", 15], ["Silk", 5]]},
	{"result": "BambooBookcase", "amount": 1, "ingredients": [["BambooBlock", 20], ["Book", 10]]},
	{"result": "BambooDresser", "amount": 1, "ingredients": [["BambooBlock", 16]]},
	{"result": "BambooCandelabra", "amount": 1, "ingredients": [["BambooBlock", 5], ["Torch", 3]]},
	{"result": "BambooCandle", "amount": 1, "ingredients": [["BambooBlock", 4], ["Torch", 1]]},
	{"result": "BambooChair", "amount": 1, "ingredients": [["BambooBlock", 4]]},
	{"result": "BambooChandelier", "amount": 1, "ingredients": [["BambooBlock", 4], ["Torch", 4], ["Chain", 1]]},
	{"result": "BambooChest", "amount": 1, "ingredients": [["BambooBlock", 8], ["IronBar", 2]]},
	{"result": "BambooClock", "amount": 1, "ingredients": [["BambooBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "BambooDoor", "amount": 1, "ingredients": [["BambooBlock", 6]]},
	{"result": "BambooLamp", "amount": 1, "ingredients": [["Torch", 1], ["BambooBlock", 3]]},
	{"result": "BambooLantern", "amount": 1, "ingredients": [["BambooBlock", 6], ["Torch", 1]]},
	{"result": "BambooPiano", "amount": 1, "ingredients": [["BambooBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "BambooSink", "amount": 1, "ingredients": [["BambooBlock", 6], ["WaterBucket", 1]]},
	{"result": "BambooSofa", "amount": 1, "ingredients": [["BambooBlock", 5], ["Silk", 2]]},
	{"result": "BambooTable", "amount": 1, "ingredients": [["BambooBlock", 8]]},
	{"result": "SandstoneColumn", "amount": 2, "ingredients": [["SmoothSandstone", 1]]},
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


func test_remaining_furniture_set_items_and_recipes() -> void:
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
