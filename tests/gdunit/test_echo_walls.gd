extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"ConfettiWallBlack": 2698,
	"EbonstoneEcho": 4486,
	"MudWallEcho": 4487,
	"PearlstoneEcho": 4488,
	"SnowWallEcho": 4489,
	"Cave6Echo": 4501,
	"Cave7Echo": 4502,
	"SpiderEcho": 4503,
	"IceEcho": 4506,
	"ObsidianBackEcho": 4507,
	"CrimstoneEcho": 4509,
	"CaveWall1Echo": 4510,
	"CaveWall2Echo": 4511,
	"Cave8Echo": 4512,
	"Corruption1Echo": 4513,
	"Corruption2Echo": 4514,
	"Corruption3Echo": 4515,
	"Corruption4Echo": 4516,
	"Crimson1Echo": 4517,
	"Crimson2Echo": 4518,
	"Crimson3Echo": 4519,
	"Crimson4Echo": 4520,
	"Dirt1Echo": 4521,
	"Dirt2Echo": 4522,
	"Dirt3Echo": 4523,
	"Dirt4Echo": 4524,
	"Hallow1Echo": 4525,
	"Hallow2Echo": 4526,
	"Hallow3Echo": 4527,
	"Hallow4Echo": 4528,
	"Jungle1Echo": 4529,
	"Jungle2Echo": 4530,
	"Jungle3Echo": 4531,
	"Jungle4Echo": 4532,
	"Lava1Echo": 4533,
	"Lava2Echo": 4534,
	"Lava3Echo": 4535,
	"Lava4Echo": 4536,
	"Rocks1Echo": 4537,
	"Rocks2Echo": 4538,
	"Rocks3Echo": 4539,
	"Rocks4Echo": 4540,
}

const RECIPES := [
	{"result": "ConfettiWallBlack", "amount": 4, "ingredients": [["ConfettiBlockBlack", 1]]},
	{"result": "EbonstoneEcho", "amount": 4, "ingredients": [["EbonstoneBlock", 1]]},
	{"result": "MudWallEcho", "amount": 4, "ingredients": [["MudBlock", 1]]},
	{"result": "PearlstoneEcho", "amount": 4, "ingredients": [["PearlstoneBlock", 1]]},
	{"result": "SnowWallEcho", "amount": 4, "ingredients": [["SnowBlock", 1]]},
	{"result": "Cave6Echo", "amount": 4, "ingredients": [["DirtBlock", 1]]},
	{"result": "Cave7Echo", "amount": 4, "ingredients": [["StoneBlock", 1]]},
	{"result": "SpiderEcho", "amount": 4, "ingredients": [["Cobweb", 1]]},
	{"result": "IceEcho", "amount": 4, "ingredients": [["IceBlock", 1]]},
	{"result": "ObsidianBackEcho", "amount": 4, "ingredients": [["Obsidian", 1]]},
	{"result": "CrimstoneEcho", "amount": 4, "ingredients": [["CrimstoneBlock", 1]]},
	{"result": "CaveWall1Echo", "amount": 4, "ingredients": [["DirtBlock", 1]]},
	{"result": "CaveWall2Echo", "amount": 4, "ingredients": [["DirtBlock", 1]]},
	{"result": "Cave8Echo", "amount": 4, "ingredients": [["StoneBlock", 1]]},
	{"result": "Corruption1Echo", "amount": 4, "ingredients": [["EbonstoneBlock", 1]]},
	{"result": "Corruption2Echo", "amount": 4, "ingredients": [["EbonstoneBlock", 1]]},
	{"result": "Corruption3Echo", "amount": 4, "ingredients": [["EbonstoneBlock", 1]]},
	{"result": "Corruption4Echo", "amount": 4, "ingredients": [["EbonstoneBlock", 1]]},
	{"result": "Crimson1Echo", "amount": 4, "ingredients": [["CrimstoneBlock", 1]]},
	{"result": "Crimson2Echo", "amount": 4, "ingredients": [["CrimstoneBlock", 1]]},
	{"result": "Crimson3Echo", "amount": 4, "ingredients": [["CrimstoneBlock", 1]]},
	{"result": "Crimson4Echo", "amount": 4, "ingredients": [["CrimstoneBlock", 1]]},
	{"result": "Dirt1Echo", "amount": 4, "ingredients": [["DirtBlock", 1]]},
	{"result": "Dirt2Echo", "amount": 4, "ingredients": [["DirtBlock", 1]]},
	{"result": "Dirt3Echo", "amount": 4, "ingredients": [["DirtBlock", 1]]},
	{"result": "Dirt4Echo", "amount": 4, "ingredients": [["DirtBlock", 1]]},
	{"result": "Hallow1Echo", "amount": 4, "ingredients": [["PearlstoneBlock", 1]]},
	{"result": "Hallow2Echo", "amount": 4, "ingredients": [["PearlstoneBlock", 1]]},
	{"result": "Hallow3Echo", "amount": 4, "ingredients": [["PearlstoneBlock", 1]]},
	{"result": "Hallow4Echo", "amount": 4, "ingredients": [["PearlstoneBlock", 1]]},
	{"result": "Jungle1Echo", "amount": 4, "ingredients": [["GrassSeeds", 1]]},
	{"result": "Jungle2Echo", "amount": 4, "ingredients": [["JungleGrassSeeds", 1]]},
	{"result": "Jungle3Echo", "amount": 4, "ingredients": [["GrassSeeds", 1]]},
	{"result": "Jungle4Echo", "amount": 4, "ingredients": [["JungleGrassSeeds", 1]]},
	{"result": "Lava1Echo", "amount": 4, "ingredients": [["Hellstone", 1]]},
	{"result": "Lava2Echo", "amount": 4, "ingredients": [["Hellstone", 1]]},
	{"result": "Lava3Echo", "amount": 4, "ingredients": [["Hellstone", 1]]},
	{"result": "Lava4Echo", "amount": 4, "ingredients": [["Hellstone", 1]]},
	{"result": "Rocks1Echo", "amount": 4, "ingredients": [["StoneBlock", 1]]},
	{"result": "Rocks2Echo", "amount": 4, "ingredients": [["StoneBlock", 1]]},
	{"result": "Rocks3Echo", "amount": 4, "ingredients": [["StoneBlock", 1]]},
	{"result": "Rocks4Echo", "amount": 4, "ingredients": [["StoneBlock", 1]]},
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


func test_echo_wall_items_and_recipes() -> void:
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
