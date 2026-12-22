extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const PYLONS := {
	"TeleportationPylonPurity": 4876,
	"TeleportationPylonJungle": 4875,
	"TeleportationPylonHallow": 4916,
	"TeleportationPylonUnderground": 4917,
	"TeleportationPylonOcean": 4918,
	"TeleportationPylonDesert": 4919,
	"TeleportationPylonSnow": 4920,
	"TeleportationPylonMushroom": 4921,
	"TeleportationPylonVictory": 4951,
	"TeleportationPylonUnderworld": 5652,
	"TeleportationPylonShimmer": 5653,
}

const SUPPORTED := {
	"Purity": "TeleportationPylonPurity",
	"Jungle": "TeleportationPylonJungle",
	"Hallow": "TeleportationPylonHallow",
	"Underground": "TeleportationPylonUnderground",
	"Ocean": "TeleportationPylonOcean",
	"Desert": "TeleportationPylonDesert",
	"Snow": "TeleportationPylonSnow",
	"Mushroom": "TeleportationPylonMushroom",
	"Victory": "TeleportationPylonVictory",
	"Underworld": "TeleportationPylonUnderworld",
	"Shimmer": "TeleportationPylonShimmer",
}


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


func test_pylon_items_registry_icons_and_placed_pylon_models() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# All 11 pylon items: vanilla localized names, original icons, inventory registration.
	for item_id in PYLONS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(PYLONS[item_id]))).override_failure_message(
			"Missing imported icon for " + str(item_id)).is_true()
		assert_str(str(TranslationServer.translate("Items.ItemName." + str(item_id)))).override_failure_message(
			"Missing item name key " + str(item_id)).is_not_equal("Items.ItemName." + str(item_id))
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# All 11 families instantiate PlacedPylon 3D models and localize DisplayName.
	var spawned := []
	for family in SUPPORTED:
		var pylon = load("res://src/PlacedPylon.cs").new()
		pylon.PylonType = family
		pylon.VoxelPos = Vector3i(family.hash() % 7, 0, 0)
		world.add_child(pylon)
		await get_tree().process_frame
		assert_bool(pylon.is_in_group("placed_pylon")).override_failure_message(
			"Pylon not in placed_pylon group: " + str(family)).is_true()
		var item_id := str(SUPPORTED[family])
		var expected_name := str(TranslationServer.translate("Items.ItemName." + item_id))
		assert_str(str(pylon.DisplayName)).override_failure_message(
			"Pylon DisplayName mismatch for " + str(family)).is_equal(expected_name)
		assert_object(pylon.get_node_or_null("PylonModel/PylonCrystalPivot")).override_failure_message(
			"Missing 3D crystal pivot for " + str(family)).is_not_null()
		spawned.append(pylon)
	assert_int(get_tree().get_nodes_in_group("placed_pylon").size()).is_equal(11)
	for pylon in spawned:
		pylon.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
