extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-SETTINGS-PANEL-INVBACK13-TEXTURES:
# Vanilla IngameOptions.Draw / Utils.DrawInvBG uses Inventory_Back13 with ten-pixel
# corners: outer options panel Color(33,15,91,255)*0.685 and side panels default
# Color(63,65,151,255)*0.785.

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

func _check_panel(panel_name: String, expected_color: Color) -> NinePatchRect:
	var ui: Control = get_tree().current_scene.get_node("MainGameUI")
	var panel := ui.find_child(panel_name, true, false) as NinePatchRect
	assert_object(panel).override_failure_message("Missing settings panel " + panel_name).is_not_null()
	if panel == null:
		return null
	assert_str(str(panel.texture.resource_path)).override_failure_message(
		panel_name + " background texture").contains("Inventory_Back13.png")
	assert_int(panel.patch_margin_left).is_equal(10)
	assert_int(panel.patch_margin_right).is_equal(10)
	assert_int(panel.patch_margin_top).is_equal(10)
	assert_int(panel.patch_margin_bottom).is_equal(10)
	assert_bool(panel.self_modulate.is_equal_approx(expected_color)).override_failure_message(
		"%s modulate %s != %s" % [panel_name, str(panel.self_modulate), str(expected_color)]).is_true()
	return panel

func test_settings_panels_use_vanilla_back13_colors_and_corners() -> void:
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
	var modal := ui.find_child("InGameSettingsModal", true, false) as Control
	assert_object(modal).is_not_null()
	if modal != null:
		assert_bool(modal.visible).override_failure_message("Settings modal should be open").is_true()

	var outer := Color(33.0 / 255.0, 15.0 / 255.0, 91.0 / 255.0, 1.0) * 0.685
	var inner := Color(63.0 / 255.0, 65.0 / 255.0, 151.0 / 255.0, 1.0) * 0.785
	_check_panel("Options", outer)
	_check_panel("Categories", inner)
	_check_panel("OptionsPage", inner)

	# Category switching keeps the same vanilla side-panel style.
	var category := ui.find_child("Category_1", true, false) as BaseButton
	assert_object(category).is_not_null()
	if category != null:
		category.emit_signal("pressed")
		await get_tree().process_frame
		_check_panel("OptionsPage", inner)
	await Helper.dispose_world(self, world)
