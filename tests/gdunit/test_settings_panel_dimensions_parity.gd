extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-INGAME-SETTINGS-FULL-PARITY panel geometry:
# Vanilla IngameOptions.Draw draws DrawInvBG over vector2 (670x480) + num3 (20)
# => outer panel 710x520 at (0,0); left column 315 wide at (30,70), right column
# 305 wide at (375,70), both 420 high. Left labels center at outer x=187.5
# (157.5 Categories-local), rows at y=70+47.5*(1+i).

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

func _assert_rect(panel: Control, name: String, pos: Vector2, size: Vector2) -> void:
	assert_object(panel).override_failure_message("Missing " + name).is_not_null()
	if panel == null:
		return
	assert_bool(panel.position.is_equal_approx(pos)).override_failure_message(
		"%s position %s != %s" % [name, str(panel.position), str(pos)]).is_true()
	assert_bool(panel.size.is_equal_approx(size)).override_failure_message(
		"%s size %s != %s" % [name, str(panel.size), str(size)]).is_true()

func _close(actual: float, expected: float, message: String, eps: float = 0.05) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.3f got %.3f" % [message, expected, actual]).is_true()

func test_settings_panels_use_vanilla_710x520_315_305_dimensions() -> void:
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

	var outer := ui.find_child("Options", true, false) as NinePatchRect
	var categories := ui.find_child("Categories", true, false) as NinePatchRect
	var page := ui.find_child("OptionsPage", true, false) as NinePatchRect
	var view := ui.find_child("IngameOptionsView", true, false) as Control
	assert_object(outer).override_failure_message("Missing Options").is_not_null()
	assert_object(view).override_failure_message("Missing IngameOptionsView").is_not_null()
	if outer != null:
		var vp := Vector2(get_tree().root.size)
		var expected_scale: float = minf(vp.y / 982.0, vp.x / 780.0)
		var expected_pos := ((vp - Vector2(710, 520) * expected_scale) * 0.5).round()
		assert_bool(outer.size.is_equal_approx(Vector2(710, 520))).override_failure_message(
			"Options size %s != (710, 520)" % str(outer.size)).is_true()
		assert_bool(outer.scale.is_equal_approx(Vector2.ONE * expected_scale)).override_failure_message(
			"Options scale %s != %s" % [str(outer.scale), str(expected_scale)]).is_true()
		assert_bool(outer.position.is_equal_approx(expected_pos)).override_failure_message(
			"Options centered position %s != %s" % [str(outer.position), str(expected_pos)]).is_true()
	_assert_rect(categories, "Categories", Vector2(30, 70), Vector2(315, 420))
	_assert_rect(page, "OptionsPage", Vector2(375, 70), Vector2(305, 420))

	# Left column matches DrawLeftSide anchor/offset math for all 8 entries.
	var left_keys := [114, 210, 63, 218, 66, 131, 118, -1]
	for i in 8:
		var rect: Rect2 = view.LeftRowRectForTest(i)
		_close(rect.position.x + rect.size.x * 0.5, 187.5, "Left row %d center x" % i)
		_close(rect.position.y + rect.size.y * 0.5, 70.0 + 47.5 * (i + 1),
			"Left row %d center y" % i)
		var expected_text: String = str(TranslationServer.translate(
			"Legacy.LegacyInterface.35" if i == 7 else "Legacy.LegacyMenu.%d" % left_keys[i]))
		assert_str(str(view.LeftRowTextForTest(i))).is_equal(expected_text)

	# Compatibility/hit proxy buttons mirror the outer geometry.
	for i in 6:
		var category: Button = null
		if categories != null:
			category = categories.find_child("Category_%d" % i, true, false) as Button
		assert_object(category).override_failure_message("Missing Category_%d" % i).is_not_null()
		if category != null:
			var center_x: float = category.position.x + category.size.x * 0.5
			assert_bool(absf(center_x - 157.5) <= 0.01).override_failure_message(
				"Category_%d center x %.2f != 157.5" % [i, center_x]).is_true()
	for proxy_name in ["ResumeBtn", "SaveExitBtn"]:
		var proxy := categories.find_child(proxy_name, true, false) as Button if categories != null else null
		assert_object(proxy).override_failure_message("Missing " + proxy_name).is_not_null()
		if proxy != null:
			_close(proxy.position.x + proxy.size.x * 0.5, 157.5, proxy_name + " center x")

	# Right column row count and labels follow IngameOptions.Draw per category.
	assert_int(int(view.CategorySlotCountForTest)).is_equal(17)
	_close(float(view.RowCenterYForTest(0)), 70.0 + 420.0 / 18.0, "General row 0 center y")
	_close(float(view.RowCenterYForTest(17)), 70.0 + 420.0 / 18.0 * 18.0, "General row 17 center y")

	var category1: Button = null
	if categories != null:
		category1 = categories.find_child("Category_1", true, false) as Button
	if category1 != null:
		category1.emit_signal("pressed")
		await get_tree().process_frame
		_assert_rect(ui.find_child("OptionsPage", true, false) as NinePatchRect,
			"OptionsPage", Vector2(375, 70), Vector2(305, 420))
		assert_int(int(view.ActiveCategory)).is_equal(1)
		assert_int(int(view.CategorySlotCountForTest)).is_equal(14)
		assert_str(str(view.RowTextForTest(0))).is_equal(str(TranslationServer.translate("Legacy.LegacyMenu.71")))
		assert_str(str(view.RowTextForTest(13))).is_equal(str(TranslationServer.translate("Main.UI.FlashyEffectsInterfaceOn")))
		_close(float(view.RowCenterYForTest(0)), 70.0 + 420.0 / 15.0, "Interface row 0 center y")
	await Helper.dispose_world(self, world)
