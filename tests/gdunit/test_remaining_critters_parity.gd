extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const CRITTERS := [
	{"type": "GoldGoldfishWalker", "sheet": 593, "frames": 6, "catch_item": "GoldGoldfish", "catchable": true},
	{"type": "Grebe2", "sheet": 609, "frames": 15, "catch_item": "Grebe", "catchable": true},
	{"type": "Dolphin", "sheet": 615, "frames": 5, "catch_item": "", "catchable": false},
	{"type": "SeaTurtle", "sheet": 625, "frames": 12, "catch_item": "", "catchable": false},
	{"type": "BoundTownSlimeYellow", "sheet": 687, "frames": 13, "catch_item": "Frog", "catchable": true},
	{"type": "OwlMimic", "sheet": 689, "frames": 13, "catch_item": "", "catchable": false},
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func test_six_remaining_critters_spawn_record_sight_and_show_bestiary_entries() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager
	var ui: Node = world.get_node("MainGameUI")
	var camera := get_tree().root.get_camera_3d()
	assert_object(camera).is_not_null()
	for entry in CRITTERS:
		var type_id := str(entry["type"])
		assert_bool(bool(spawner.CritterCatchableForTest(type_id))).override_failure_message(
			"Catchable flag mismatch for " + type_id).is_equal(bool(entry["catchable"]))
		assert_str(str(spawner.CritterCatchItemForTest(type_id))).override_failure_message(
			"Catch item mismatch for " + type_id).is_equal(str(entry["catch_item"]))
		var critter = spawner.SpawnAmbientCritterForTest(
			type_id, player.global_position + Vector3(0.0, 1.0, -2.0))
		assert_object(critter).override_failure_message("Could not spawn " + type_id).is_not_null()
		if critter == null:
			continue
		assert_str(str(critter.TypeId)).is_equal(type_id)
		assert_bool(bool(critter.Catchable)).is_equal(bool(entry["catchable"]))
		assert_int(int(critter.Health.MaxHealth)).override_failure_message(
			"Vanilla critter HP 5 for " + type_id).is_equal(5)
		var sprite = critter.get_node_or_null("Hd2dSprite")
		assert_object(sprite).override_failure_message("Missing Hd2dSprite for " + type_id).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("NPC_%d" % int(entry["sheet"]))
			assert_int(int(sprite.TotalFrames)).is_equal(int(entry["frames"]))
		assert_bool(bool(world.WorldEvents.HasBestiarySighted(type_id))).override_failure_message(
			"Spawning should record Bestiary sight for " + type_id).is_true()
		critter.queue_free()
		await get_tree().process_frame

	# Open the Bestiary and verify all six entries appear with vanilla names and sprites.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book := ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var search := ui.find_child("BestiarySearch", true, false) as LineEdit
	var selected := ui.find_child("SelectedEntry", true, false) as Label
	var selected_icon := ui.find_child("SelectedIcon", true, false) as TextureRect
	var selected_category := ui.find_child("SelectedCategory", true, false) as Label
	assert_object(search).is_not_null()
	assert_object(selected).is_not_null()
	assert_object(selected_icon).is_not_null()
	assert_object(selected_category).is_not_null()
	if search != null and selected != null and selected_icon != null and selected_category != null:
		for entry in CRITTERS:
			var type_id := str(entry["type"])
			search.text = type_id
			search.emit_signal("text_changed", type_id)
			await get_tree().process_frame
			var button = ui.find_child("Entry_" + type_id, true, false) as TextureButton
			assert_object(button).override_failure_message("Missing Bestiary entry " + type_id).is_not_null()
			if button == null:
				continue
			assert_bool(button.is_visible_in_tree()).override_failure_message(
				"Bestiary entry not visible: " + type_id).is_true()
			button.emit_signal("pressed")
			await get_tree().process_frame
			var expected_name := str(TranslationServer.translate("NPCs.NPCName." + type_id))
			assert_str(selected.text).override_failure_message(
				"Bestiary name mismatch for " + type_id).is_equal(expected_name)
			assert_str(selected_category.text).is_equal(
				str(TranslationServer.translate("Main.Terraria3D.UI.BestiaryCritter")))
			var atlas = selected_icon.texture as AtlasTexture
			assert_object(atlas).override_failure_message(
				"Bestiary icon should use NPC sheet for " + type_id).is_not_null()
			if atlas != null:
				assert_str(atlas.atlas.resource_path.get_file()).is_equal("NPC_%d.png" % int(entry["sheet"]))
		# Critters are shown alongside town NPCs in the town/critter filter tab.
		var filter_btn := ui.find_child("BestiaryFilterButton", true, false) as TextureButton
		if filter_btn != null:
			filter_btn.emit_signal("pressed")
			await get_tree().process_frame
			var town_btn := ui.find_child("BestiaryFilter_town", true, false) as Button
			assert_object(town_btn).is_not_null()
			if town_btn != null:
				assert_bool(town_btn.disabled).is_false()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
