extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-SHARKFIN-SANDSHARK-SOURCE:
# Vanilla ItemDropDatabase.RegisterMiscDrops: all 4 SandShark variants (542-545)
# roll Shark Fin (ItemID 319) at 1/8. Verify the in-game Bestiary drop list surfaces
# SharkFin for each variant (with 20..55 CopperCoin kept).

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

func test_sand_shark_variants_expose_shark_fin_drop_in_bestiary() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = world.get_node("MainGameUI")
	for type_id in ["SandShark", "SandsharkCorrupt", "SandsharkCrimson", "SandsharkHallow"]:
		for _i in range(50):
			world.WorldEvents.RecordBestiaryKill(str(type_id))
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).override_failure_message("Missing BestiaryButton").is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	assert_object(drop_list).override_failure_message("Missing BestiaryDropList").is_not_null()
	for type_id in ["SandShark", "SandsharkCorrupt", "SandsharkCrimson", "SandsharkHallow"]:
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
		assert_bool(found.has("SharkFin")).override_failure_message(
			"Bestiary drop row missing SharkFin for %s (has %s)" % [str(type_id), str(found.keys())]).is_true()
		assert_bool(found.has("CopperCoin")).override_failure_message(
			"Bestiary drop row missing CopperCoin for %s (has %s)" % [str(type_id), str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
