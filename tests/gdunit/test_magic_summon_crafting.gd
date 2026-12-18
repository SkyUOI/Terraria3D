extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ICONS := {
	"TopazStaff": 740,
	"SapphireStaff": 741,
	"EmeraldStaff": 742,
	"RubyStaff": 743,
	"AmberStaff": 3377,
	"SpaceGun": 127,
	"MeteorStaff": 2750,
	"HornetStaff": 2364,
	"SpiderStaff": 2551,
	"QueenSpiderStaff": 2366,
	"FlinxStaff": 5069,
	"StardustCellStaff": 3474,
	"StardustDragonStaff": 3531,
	"NebulaArcanum": 3476,
	"NebulaBlaze": 3542,
	"SolarEruption": 3473,
	"DayBreak": 3543,
	"VortexBeater": 3475,
	"Phantasm": 3540,
}

const RECIPES := [
	{"result": "TopazStaff", "ingredients": [["TinBar", 7], ["Topaz", 8]]},
	{"result": "SapphireStaff", "ingredients": [["SilverBar", 7], ["Sapphire", 8]]},
	{"result": "EmeraldStaff", "ingredients": [["TungstenBar", 7], ["Emerald", 8]]},
	{"result": "RubyStaff", "ingredients": [["GoldBar", 7], ["Ruby", 8]]},
	{"result": "AmberStaff", "ingredients": [["FossilOre", 10], ["Amber", 8]]},
	{"result": "SpaceGun", "ingredients": [["MeteoriteBar", 20]]},
	{"result": "MeteorStaff", "ingredients": [["MeteoriteBar", 20], ["PixieDust", 10], ["SoulofLight", 10]]},
	{"result": "HornetStaff", "ingredients": [["BeeWax", 14]]},
	{"result": "SpiderStaff", "ingredients": [["SpiderFang", 16]]},
	{"result": "QueenSpiderStaff", "ingredients": [["SpiderFang", 24]]},
	{"result": "FlinxStaff", "ingredients": [["FlinxFur", 6], ["GoldBar", 10]]},
	{"result": "StardustCellStaff", "ingredients": [["FragmentStardust", 18]]},
	{"result": "StardustDragonStaff", "ingredients": [["FragmentStardust", 18]]},
	{"result": "NebulaArcanum", "ingredients": [["FragmentNebula", 18]]},
	{"result": "NebulaBlaze", "ingredients": [["FragmentNebula", 18]]},
	{"result": "SolarEruption", "ingredients": [["FragmentSolar", 18]]},
	{"result": "DayBreak", "ingredients": [["FragmentSolar", 18]]},
	{"result": "VortexBeater", "ingredients": [["FragmentVortex", 18]]},
	{"result": "Phantasm", "ingredients": [["FragmentVortex", 18]]},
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


func test_magic_summon_crafting_icons_recipes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Vanilla names, imported original icons and inventory registration for all 19 items.
	for item_id in ICONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ICONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Exact 19 recipes: craft with precise ingredients, consume all, fail when short.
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

	await Helper.dispose_world(self, world)
