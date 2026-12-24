extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-SETTINGS-RIGHT-CONTENT-ANCHOR-PARITY:
# Vanilla IngameOptions.Draw right anchor vector6.X = vector3.X + 670*3/4
# => outer-local 522.5 (page-local 147.5) for headings and toggle rows;
# slider rows shift anchor by num=70 => label center page-local 77.5,
# value bar starts page-local 152 with width ~133.5.

const RIGHT_CENTER := 147.5
const SLIDER_LABEL_CENTER := 77.5
const SLIDER_X := 152.0
const SLIDER_W := 133.5

func _spawn_world() -> Array:
	get_tree().root.size = Vector2i(1536, 900)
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _close(x: float, expected: float, label: String) -> void:
	assert_bool(absf(x - expected) <= 0.05).override_failure_message(
		"%s: expected %.2f got %.2f" % [label, expected, x]).is_true()

func test_settings_right_content_uses_vanilla_anchor_positions() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	var settings_button := ui.find_child("VanillaSettingsButton", true, false) as BaseButton
	assert_object(settings_button).override_failure_message("Missing Settings button").is_not_null()
	if settings_button == null:
		await Helper.dispose_world(self, world)
		return
	settings_button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var page := ui.find_child("OptionsPage", true, false) as Control
	assert_object(page).override_failure_message("Missing OptionsPage").is_not_null()
	if page == null:
		await Helper.dispose_world(self, world)
		return

	var headings := page.find_children("Heading", "Label", true, false)
	assert_int(headings.size()).override_failure_message("Audio page should have headings").is_greater(0)
	for heading in headings:
		var label := heading as Label
		_close(label.position.x + label.size.x * 0.5, RIGHT_CENTER,
			"Heading center " + str(label.text))

	for slider_name in ["MusicVolume", "SoundVolume", "CameraZoom", "UiScale"]:
		var slider := page.find_child(slider_name, true, false) as HSlider
		var label := page.find_child(slider_name + "Value", true, false) as Label
		assert_object(slider).override_failure_message("Missing " + str(slider_name)).is_not_null()
		assert_object(label).override_failure_message("Missing %sValue" % str(slider_name)).is_not_null()
		if slider != null:
			_close(slider.position.x, SLIDER_X, slider_name + " x")
			_close(slider.size.x, SLIDER_W, slider_name + " width")
		if label != null:
			_close(label.position.x + label.get_combined_minimum_size().x * 0.5,
				SLIDER_LABEL_CENTER, slider_name + " label center")

	for action_name in ["AutoSave", "ToggleCamBtn"]:
		var button := page.find_child(action_name, true, false) as Button
		assert_object(button).override_failure_message("Missing " + action_name).is_not_null()
		if button != null:
			_close(button.position.x + button.size.x * 0.5, RIGHT_CENTER, action_name + " center")
			_close(button.size.x, 300.0, action_name + " width")

	# Changing a slider value re-centers the updated label around the vanilla anchor.
	var music := page.find_child("MusicVolume", true, false) as HSlider
	if music != null:
		music.value = 0.42
		await get_tree().process_frame
		var label := page.find_child("MusicVolumeValue", true, false) as Label
		assert_object(label).is_not_null()
		if label != null:
			_close(label.position.x + label.get_combined_minimum_size().x * 0.5,
				SLIDER_LABEL_CENTER, "MusicVolumeValue after value change")

	# Category switch keeps the same right-column anchors.
	var category1 := ui.find_child("Category_1", true, false) as BaseButton
	assert_object(category1).is_not_null()
	if category1 != null:
		category1.emit_signal("pressed")
		await get_tree().process_frame
		var show_tips := page.find_child("ShowTips", true, false) as Button
		assert_object(show_tips).is_not_null()
		if show_tips != null:
			_close(show_tips.position.x + show_tips.size.x * 0.5, RIGHT_CENTER, "ShowTips center")
		var switched_headings := page.find_children("Heading", "Label", true, false)
		assert_int(switched_headings.size()).is_greater(0)
		for heading in switched_headings:
			var label := heading as Label
			_close(label.position.x + label.size.x * 0.5, RIGHT_CENTER,
				"Interface Heading center " + str(label.text))
	await Helper.dispose_world(self, world)
