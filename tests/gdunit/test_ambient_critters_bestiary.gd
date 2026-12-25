extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const SHEETS := {
	"Goldfish": 55, "Firefly": 355, "Mouse": 300, "LightningBug": 358,
	"Snail": 359, "GlowingSnail": 360, "Bird": 74, "Squirrel": 299,
	"Bunny": 46, "Frog": 361, "Duck": 362, "Scorpion": 367,
	"Penguin": 148, "Grasshopper": 377, "Grubby": 485, "Sluggy": 486,
	"Buggy": 487, "SquirrelRed": 538, "BlackDragonfly": 595, "BlueDragonfly": 596,
	"GreenDragonfly": 597, "OrangeDragonfly": 598, "RedDragonfly": 599,
	"YellowDragonfly": 600, "GoldDragonfly": 601, "Seagull": 602,
	"Owl": 611, "Turtle": 616, "TurtleJungle": 617, "ScarletMacaw": 671,
	"BlueMacaw": 672, "Toucan": 673, "YellowCockatiel": 674, "GrayCockatiel": 675,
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
	world.get_node("SpawnManager").set_physics_process(false)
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

func _open_bestiary(ui: Node) -> void:
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book := ui.find_child("BestiaryButton", true, false) as TextureButton
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame

func _close_bestiary(ui: Node) -> void:
	var close_btn := ui.find_child("CloseBestiary", true, false) as TextureButton
	if close_btn != null:
		close_btn.emit_signal("pressed")
		await get_tree().process_frame
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame

func test_all_34_ambient_critters_have_unlocked_bestiary_entries_sheets_and_progress() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager
	var ui: Node = world.get_node("MainGameUI")
	await _open_bestiary(ui)
	var progress_before := int(round((ui.find_child("BestiaryProgressBar", true, false) as ProgressBar).value))
	await _close_bestiary(ui)
	# Spawn every original AmbientCritter once so each records a Bestiary sight.
	for type_id in SHEETS:
		var critter = spawner.SpawnAmbientCritterForTest(
			str(type_id), player.global_position + Vector3(0.0, 1.0, -2.0))
		assert_object(critter).override_failure_message("Could not spawn " + str(type_id)).is_not_null()
		if critter != null:
			assert_bool(bool(world.WorldEvents.HasBestiarySighted(str(type_id)))).override_failure_message(
				"Sight not recorded for " + str(type_id)).is_true()
			critter.queue_free()
			await get_tree().process_frame
	await _open_bestiary(ui)
	var progress_after := int(round((ui.find_child("BestiaryProgressBar", true, false) as ProgressBar).value))
	assert_int(progress_after).override_failure_message(
		"Bestiary progress should increase after sighting 34 ambient critters (%d -> %d)" % [
			progress_before, progress_after]).is_greater(progress_before)
	var search := ui.find_child("BestiarySearch", true, false) as LineEdit
	var selected := ui.find_child("SelectedEntry", true, false) as Label
	var icon := ui.find_child("SelectedIcon", true, false) as TextureRect
	var category := ui.find_child("SelectedCategory", true, false) as Label
	assert_object(search).is_not_null()
	assert_object(selected).is_not_null()
	assert_object(icon).is_not_null()
	assert_object(category).is_not_null()
	if search != null and selected != null and icon != null and category != null:
		var critter_label := str(TranslationServer.translate("Main.Terraria3D.UI.BestiaryCritter"))
		for type_id in SHEETS:
			var type_name := str(type_id)
			search.text = type_name
			search.emit_signal("text_changed", type_name)
			await get_tree().process_frame
			var button := ui.find_child("Entry_" + type_name, true, false) as TextureButton
			assert_object(button).override_failure_message(
				"Missing Bestiary entry " + type_name).is_not_null()
			if button == null:
				continue
			assert_bool(button.is_visible_in_tree()).override_failure_message(
				"Bestiary entry not visible " + type_name).is_true()
			button.emit_signal("pressed")
			await get_tree().process_frame
			var expected_name := str(TranslationServer.translate("NPCs.NPCName." + type_name))
			assert_str(selected.text).override_failure_message(
				"Wrong name for " + type_name).is_equal(expected_name)
			assert_str(category.text).override_failure_message(
				"Wrong category for " + type_name).is_equal(critter_label)
			var atlas := icon.texture as AtlasTexture
			assert_object(atlas).override_failure_message(
				"Missing NPC sheet icon for " + type_name).is_not_null()
			if atlas != null:
				assert_str(atlas.atlas.resource_path.get_file()).override_failure_message(
					"Wrong icon sheet for " + type_name).is_equal("NPC_%d.png" % int(SHEETS[type_id]))
	# The town/critter filter tab includes these critter entries.
		search.text = "Goldfish"
		search.emit_signal("text_changed", "Goldfish")
		await get_tree().process_frame
		var filter_btn := ui.find_child("BestiaryFilterButton", true, false) as TextureButton
		if filter_btn != null:
			filter_btn.emit_signal("pressed")
			await get_tree().process_frame
			var town_btn := ui.find_child("BestiaryFilter_town", true, false) as Button
			assert_object(town_btn).is_not_null()
			if town_btn != null:
				assert_bool(town_btn.disabled).is_false()
				town_btn.emit_signal("pressed")
				await get_tree().process_frame
				var goldfish_entry := ui.find_child("Entry_Goldfish", true, false) as TextureButton
				assert_object(goldfish_entry).is_not_null()
				if goldfish_entry != null:
					assert_bool(goldfish_entry.is_visible_in_tree()).is_true()
	await _close_bestiary(ui)
	await Helper.dispose_world(self, world)
