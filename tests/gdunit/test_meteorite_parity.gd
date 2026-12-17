extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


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
			npc.set_physics_process(false)
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.MeteorNaturalRollOverrideForTest = -1.0
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _feed_contains(ui: Node, text: String) -> bool:
	var count := int(ui.StatusFeedCount)
	for i in range(0, count):
		if str(ui.StatusFeedText(i)).contains(text):
			return true
	return false


func test_meteorite_blocks_items_recipe_and_natural_landing() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	var ui = world.get_node("MainGameUI")

	# Vanilla Item 116 (Meteorite block) and Item 117 (Meteorite Bar) are registered.
	player.ClearMainInventory()
	player.GiveItem("Meteorite", 5)
	player.GiveItem("MeteoriteBar", 2)
	assert_int(player.CountInventoryItem("Meteorite")).is_equal(5)
	assert_int(player.CountInventoryItem("MeteoriteBar")).is_equal(2)
	assert_str(str(TranslationServer.translate("Items.ItemName.Meteorite"))).override_failure_message(
		"Meteorite item name key should resolve").is_not_equal("Items.ItemName.Meteorite")
	assert_str(str(TranslationServer.translate("Items.ItemName.MeteoriteBar"))).override_failure_message(
		"Meteorite Bar item name key should resolve").is_not_equal("Items.ItemName.MeteoriteBar")
	assert_str(str(TranslationServer.translate("Legacy.LegacyWorldGen.59"))).override_failure_message(
		"Meteor landing status message should resolve from vanilla locales").is_not_equal(
		"Legacy.LegacyWorldGen.59")

	# Block metadata + placeable/drop mapping + vanilla Furnace recipe 3 Meteorite -> 1 MeteoriteBar.
	assert_int(world.GetBlockModel("Meteorite")).override_failure_message(
		"Meteorite block model must be registered").is_greater(0)
	player.ClearMainInventory()
	player.GiveItem("Meteorite", 3)
	assert_bool(player.CraftItem("MeteoriteBar")).override_failure_message(
		"Furnace recipe 3 Meteorite -> 1 MeteoriteBar should craft").is_true()
	assert_int(player.CountInventoryItem("MeteoriteBar")).is_equal(1)
	assert_int(player.CountInventoryItem("Meteorite")).is_equal(0)

	# Natural meteor schedule requires Eater of Worlds or Brain of Cthulhu defeat.
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	events.MeteorNaturalRollOverrideForTest = 0.0
	cycle.SetMinutes(1430.0)
	events.AdvanceWeatherClock(0.1)
	assert_bool(bool(events.MeteorSpawnPending)).override_failure_message(
		"Meteor must not schedule before a world evil boss is defeated").is_false()
	events.EndBloodMoon()

	world.MarkBossDefeated("EaterOfWorlds")
	# Returns to daytime to reset the dusk transition, then roll 0.5 must not schedule (1/50 chance).
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	events.MeteorNaturalRollOverrideForTest = 0.5
	cycle.SetMinutes(1430.0)
	events.AdvanceWeatherClock(0.1)
	assert_bool(bool(events.MeteorSpawnPending)).override_failure_message(
		"Meteor dusk roll 0.5 must not schedule a meteor").is_false()
	events.EndBloodMoon()

	# Roll 0 schedules at dusk, stays pending until midnight, then lands at midnight.
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	events.MeteorNaturalRollOverrideForTest = 0.0
	cycle.SetMinutes(1430.0)
	events.AdvanceWeatherClock(0.1)
	assert_bool(bool(events.MeteorSpawnPending)).override_failure_message(
		"Roll 0 at dusk after Eater of Worlds should schedule a meteor").is_true()
	assert_int(int(events.MeteorLandingCount)).is_equal(0)

	cycle.SetMinutes(5.0)
	events.AdvanceWeatherClock(0.1)
	assert_bool(bool(events.MeteorSpawnPending)).override_failure_message(
		"Meteor should land at midnight").is_false()
	assert_int(int(events.MeteorLandingCount)).is_equal(1)
	assert_int(int(events.LastMeteorBlockCount)).override_failure_message(
		"Meteor should place Meteorite blocks").is_greater(10)

	var local_player: Vector3 = world.Terrain.to_local(player.global_position)
	var center: Vector3 = events.LastMeteorCenter
	var horizontal := Vector2(center.x - local_player.x, center.z - local_player.z).length()
	assert_bool(horizontal >= 24.0 and horizontal <= 40.0).override_failure_message(
		"Meteor crater should land 26..38 blocks from the player, got %.1f" % horizontal).is_true()

	var sample: Vector3i = events.LastMeteorSampleCell
	var tool = world.Terrain.get_voxel_tool()
	assert_int(int(tool.get_voxel(sample))).override_failure_message(
		"Meteor sample cell %s should contain the Meteorite model" % sample).is_equal(
		int(world.GetBlockModel("Meteorite")))
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_feed_contains(ui, str(TranslationServer.translate("Legacy.LegacyWorldGen.59")))).override_failure_message(
		"Status feed should announce the meteor landing").is_true()

	# Manual DropMeteor (Journey button hook) creates a second independent crater.
	assert_bool(events.DropMeteor()).override_failure_message(
		"Manual DropMeteor should succeed").is_true()
	assert_int(int(events.MeteorLandingCount)).is_equal(2)
	assert_int(int(events.LastMeteorBlockCount)).is_greater(10)

	await Helper.dispose_world(self, world)

