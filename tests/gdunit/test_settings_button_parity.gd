extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-SETTINGS-BUTTON-VANILLA-PARITY:
# Main.DrawInterface_29_SettingsButton / DrawSettingButton center, scale and text ratio.

func _spawn_world() -> Array:
	# GdUnit headless defaults to a 64x64 root; mirror the 1536x900 reference window.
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


func _close(actual: float, expected: float, message: String, epsilon: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func test_settings_button_vanilla_center_font_ratio_scale_and_visibility() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	var settings := ui.find_child("VanillaSettingsButton", true, false) as Button
	assert_object(settings).override_failure_message("VanillaSettingsButton missing").is_not_null()
	if settings == null:
		await Helper.dispose_world(self, world)
		return

	# DeathText 1:1 native 45 + 2px vanilla 4-way outline; localized text uses Ui(62).
	assert_int(int(ui.SettingsFontSizeForTest)).override_failure_message(
		"Settings button must use 1:1 DeathText native font size 45 before vanilla (scale-0.2)").is_equal(45)
	assert_int(int(ui.SettingsOutlineSizeForTest)).is_equal(2)
	var expected_text := str(TranslationServer.translate("Legacy.LegacyInterface.62"))
	assert_str(settings.text).is_equal(expected_text)
	for color_name in ["font_color", "font_hover_color", "font_pressed_color", "font_focus_color"]:
		assert_bool(settings.has_theme_color_override(color_name)).is_true()
		assert_bool(settings.get_theme_color(color_name).is_equal_approx(Color.WHITE)).is_true()

	# Anchor center (UIScreenWidth - 110, UIScreenHeight - 20) with equipment push-side rule.
	var hud_size: Vector2 = ui.SettingsVirtualHudSizeForTest
	var map = ui.find_child("MinimapWidget", true, false)
	var minimap_height := 256.0 if map != null and bool(map.CornerVisible) else 0.0
	var equipment_bottom := 174.0 + minimap_height + 47.6 * 8.0
	var expected_anchor := Vector2(hud_size.x - 110.0, hud_size.y - 20.0)
	if expected_anchor.y - 28.0 <= equipment_bottom:
		expected_anchor = Vector2(hud_size.x - 250.0, equipment_bottom - 47.0 + 30.0)
	# Keep the largest hovered glyph rect ((0.96-0.2)*textRatio) inside the HUD.
	var ratio_early: float = float(ui.SettingsTextRatioForTest)
	var hover_render_scale: float = (0.96 - 0.2) * ratio_early
	var half_extent: Vector2 = settings.size * (hover_render_scale * 0.5)
	expected_anchor.x = clampf(expected_anchor.x, 2.0 + half_extent.x, hud_size.x - 2.0 - half_extent.x)
	expected_anchor.y = clampf(expected_anchor.y, 2.0 + half_extent.y, hud_size.y - 2.0 - half_extent.y)
	var anchor: Vector2 = ui.SettingsAnchorForTest
	assert_bool(anchor.is_equal_approx(expected_anchor)).override_failure_message(
		"Settings anchor expected %s got %s" % [str(expected_anchor), str(anchor)]).is_true()

	# The rendered button rect must remain fully inside the visible viewport at rest.
	var viewport := get_tree().root.get_visible_rect()
	assert_bool(viewport.encloses(settings.get_global_rect())).override_failure_message(
		"Settings button rect %s must fit inside viewport %s (hang %s)" % [
			str(settings.get_global_rect()), str(viewport), settings.text]).is_true()

	# Centered around anchor in physical screen coordinates after UIScale transform.
	var hud_root := ui.find_child("VanillaHudRoot", true, false) as Control
	assert_object(hud_root).is_not_null()
	if hud_root != null:
		var expected_center: Vector2 = hud_root.get_global_transform_with_canvas() * anchor
		var actual_center: Vector2 = ui.SettingsButtonGlobalCenterForTest()
		assert_bool(actual_center.distance_to(expected_center) <= 1.5).override_failure_message(
			"Settings DeathText center expected %s got %s" % [str(expected_center), str(actual_center)]).is_true()

	# Text width is normalized by MouseText "Settings" / localized width; rest scale target 0.8.
	var ratio: float = float(ui.SettingsTextRatioForTest)
	assert_bool(ratio > 0.1).is_true()
	_close(float(ui.SettingsRenderScaleForTest), (0.8 - 0.2) * ratio, "resting DeathText render scale", 0.02)

	# Hover scale steps +0.02/frame up to 0.96; exit steps -0.02/frame back to 0.8.
	settings.emit_signal("mouse_entered")
	assert_bool(bool(ui.SettingsHoveredForTest)).is_true()
	await get_tree().create_timer(0.30).timeout
	assert_bool(float(ui.SettingsNativeScaleForTest) >= 0.95).override_failure_message(
		"Hovered Settings scale should approach 0.96, got %.3f" % float(ui.SettingsNativeScaleForTest)).is_true()
	assert_bool(viewport.encloses(settings.get_global_rect())).override_failure_message(
		"Hovered Settings button rect %s must remain inside viewport %s" % [
			str(settings.get_global_rect()), str(viewport)]).is_true()
	_close(float(ui.SettingsRenderScaleForTest), (0.96 - 0.2) * ratio, "hovered DeathText render scale", 0.02)
	settings.emit_signal("mouse_exited")
	assert_bool(bool(ui.SettingsHoveredForTest)).is_false()
	await get_tree().create_timer(0.30).timeout
	assert_bool(float(ui.SettingsNativeScaleForTest) <= 0.81).override_failure_message(
		"Unhovered Settings scale should return to 0.8, got %.3f" % float(ui.SettingsNativeScaleForTest)).is_true()

	# Vanilla DrawInterface_29_SettingsButton only draws while inventory/options/dead.
	assert_bool(bool(ui.SettingsButtonVisibleInTreeForTest)).is_true()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(ui.SettingsButtonVisibleInTreeForTest)).override_failure_message(
		"Settings button must hide when inventory closes").is_false()
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(ui.SettingsButtonVisibleInTreeForTest)).is_true()
	await Helper.dispose_world(self, world)
