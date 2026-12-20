extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"BlueTorch": 427,
	"RedTorch": 428,
	"GreenTorch": 429,
	"PurpleTorch": 430,
	"WhiteTorch": 431,
	"YellowTorch": 432,
	"CursedTorch": 523,
	"OrangeTorch": 1245,
	"IchorTorch": 1333,
	"RainbowTorch": 3045,
	"PinkTorch": 3114,
	"CoralTorch": 4384,
	"Campfire": 966,
	"CursedCampfire": 3046,
	"DemonCampfire": 3047,
	"FrozenCampfire": 3048,
	"IchorCampfire": 3049,
	"RainbowCampfire": 3050,
	"Rope": 965,
	"RopeCoil": 985,
	"VineRope": 2996,
	"VineRopeCoil": 3005,
	"SilkRope": 3077,
	"WebRope": 3078,
	"SilkRopeCoil": 3079,
	"WebRopeCoil": 3080,
	"BlackThread": 254,
}

const RECIPES := [
	{"result": "BlueTorch", "amount": 10, "ingredients": [["Torch", 10], ["Sapphire", 1]]},
	{"result": "RedTorch", "amount": 10, "ingredients": [["Torch", 10], ["Ruby", 1]]},
	{"result": "GreenTorch", "amount": 10, "ingredients": [["Torch", 10], ["Emerald", 1]]},
	{"result": "PurpleTorch", "amount": 10, "ingredients": [["Torch", 10], ["Amethyst", 1]]},
	{"result": "WhiteTorch", "amount": 10, "ingredients": [["Torch", 10], ["Diamond", 1]]},
	{"result": "YellowTorch", "amount": 10, "ingredients": [["Torch", 10], ["Topaz", 1]]},
	{"result": "CursedTorch", "amount": 33, "ingredients": [["Torch", 33], ["CursedFlame", 1]]},
	{"result": "OrangeTorch", "amount": 20, "ingredients": [["Torch", 20], ["Amber", 1]]},
	{"result": "IchorTorch", "amount": 33, "ingredients": [["Torch", 33], ["Ichor", 1]]},
	{"result": "RainbowTorch", "amount": 10, "ingredients": [["Torch", 10], ["RainbowBrick", 1]]},
	{"result": "PinkTorch", "amount": 3, "ingredients": [["Wood", 1], ["PinkGel", 1]]},
	{"result": "CoralTorch", "amount": 3, "ingredients": [["Torch", 3], ["Coral", 1]]},
	{"result": "Campfire", "amount": 1, "ingredients": [["Wood", 10], ["Torch", 5]]},
	{"result": "CursedCampfire", "amount": 1, "ingredients": [["Wood", 10], ["CursedTorch", 5]]},
	{"result": "DemonCampfire", "amount": 1, "ingredients": [["Wood", 10], ["DemonTorch", 5]]},
	{"result": "FrozenCampfire", "amount": 1, "ingredients": [["Wood", 10], ["IceTorch", 5]]},
	{"result": "IchorCampfire", "amount": 1, "ingredients": [["Wood", 10], ["IchorTorch", 5]]},
	{"result": "RainbowCampfire", "amount": 1, "ingredients": [["Wood", 10], ["RainbowTorch", 5]]},
	{"result": "RopeCoil", "amount": 1, "ingredients": [["Rope", 10]]},
	{"result": "VineRopeCoil", "amount": 1, "ingredients": [["VineRope", 10]]},
	{"result": "SilkRope", "amount": 30, "ingredients": [["Silk", 1]]},
	{"result": "WebRope", "amount": 3, "ingredients": [["Cobweb", 1]]},
	{"result": "SilkRopeCoil", "amount": 1, "ingredients": [["SilkRope", 10]]},
	{"result": "WebRopeCoil", "amount": 1, "ingredients": [["WebRope", 10]]},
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


func test_torch_campfire_rope_items_and_recipes() -> void:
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
