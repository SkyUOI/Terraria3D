extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"Acorn": 27,
	"Moonglow": 314,
	"Blinkroot": 315,
	"Deathweed": 316,
	"Waterleaf": 317,
	"Fireblossom": 318,
	"Shiverthorn": 2358,
	"WormTooth": 69,
	"BlackLens": 236,
	"Leather": 259,
	"SharkFin": 319,
	"Feather": 320,
	"GrassSeeds": 62,
	"MushroomGrassSeeds": 194,
	"JungleGrassSeeds": 195,
	"DaybloomSeeds": 307,
	"MoonglowSeeds": 308,
	"BlinkrootSeeds": 309,
	"DeathweedSeeds": 310,
	"WaterleafSeeds": 311,
	"FireblossomSeeds": 312,
	"HallowedSeeds": 369,
	"ShiverthornSeeds": 2357,
	"PumpkinSeed": 1828,
	"AshGrassSeeds": 5214,
	"GemTreeTopazSeed": 4851,
	"GemTreeAmethystSeed": 4852,
	"GemTreeSapphireSeed": 4853,
	"GemTreeEmeraldSeed": 4854,
	"GemTreeRubySeed": 4855,
	"GemTreeDiamondSeed": 4856,
	"GemTreeAmberSeed": 4857,
	"VanityTreeSakuraSeed": 4871,
	"VanityTreeYellowWillowSeed": 4907,
	"SkyBlueFlower": 1109,
}

const RECIPES := [
	{"result": "GemTreeTopazSeed", "ingredients": [["Acorn", 1], ["Topaz", 1]]},
	{"result": "GemTreeAmethystSeed", "ingredients": [["Acorn", 1], ["Amethyst", 1]]},
	{"result": "GemTreeSapphireSeed", "ingredients": [["Acorn", 1], ["Sapphire", 1]]},
	{"result": "GemTreeEmeraldSeed", "ingredients": [["Acorn", 1], ["Emerald", 1]]},
	{"result": "GemTreeRubySeed", "ingredients": [["Acorn", 1], ["Ruby", 1]]},
	{"result": "GemTreeDiamondSeed", "ingredients": [["Acorn", 1], ["Diamond", 1]]},
	{"result": "GemTreeAmberSeed", "ingredients": [["Acorn", 1], ["Amber", 1]]},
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


func test_flora_alchemy_materials_icons_recipes_and_black_lens_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Vanilla names, imported original icons and inventory registration for all 35 items.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact 7 Gemcorn hand recipes: craft, consume all, fail when short.
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).override_failure_message(
			result_id + " result count").is_equal(1)
		for entry in ingredients:
			assert_int(int(player.CountInventoryItem(str(entry[0])))).override_failure_message(
				result_id + " should consume " + str(entry[0])).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ingredients.size()):
			var entry = ingredients[idx]
			var qty := int(entry[1])
			if idx == ingredients.size() - 1:
				qty -= 1
			if qty > 0:
				player.GiveItem(str(entry[0]), qty)
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()

	# Bestiary drop rows: DemonEye and CataractEye include vanilla 1/100 Black Lens.
	var ui = world.get_node("MainGameUI")
	for type_id in ["DemonEye", "CataractEye"]:
		for _i in range(50):
			world.WorldEvents.RecordBestiaryKill(str(type_id))
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	assert_object(drop_list).is_not_null()
	for type_id in ["DemonEye", "CataractEye"]:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		assert_object(entry).override_failure_message("Missing Bestiary entry " + str(type_id)).is_not_null()
		if entry == null:
			continue
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children():
				found[str(row.get_meta("item_id", ""))] = true
		assert_bool(found.has("BlackLens")).override_failure_message(
			"Bestiary drop row missing BlackLens for %s (has %s)" % [str(type_id), str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
