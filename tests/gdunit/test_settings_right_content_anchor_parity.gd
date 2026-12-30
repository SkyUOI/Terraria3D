extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for vanilla IngameOptions right-column anchors:
# anchor x = vector3.X + 670*3/4 => outer-local 522.5 (page-local 147.5);
# slider rows shift anchor by num=70 => outer 452.5 (page-local 77.5);
# DrawValueBar right edge = vector3.X + 670 - 10 - 20 => outer 660 (page-local 285),
# width = (int)(178 * 0.75) = 133, height = (int)(16 * 0.75) = 12, left page-local 152.

const PAGE_X := 375.0
const RIGHT_CENTER := 147.5
const SLIDER_LABEL_CENTER := 77.5
const BAR_LEFT := 152.0
const BAR_WIDTH := 133.0
const BAR_HEIGHT := 12.0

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

func _close(x: float, expected: float, label: String, eps: float = 0.05) -> void:
	assert_bool(absf(x - expected) <= eps).override_failure_message(
		"%s: expected %.2f got %.2f" % [label, expected, x]).is_true()

func _center_x(rect: Rect2, page_local: bool = true) -> float:
	var x: float = rect.position.x + rect.size.x * 0.5
	return x - PAGE_X if page_local else x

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
	var view = ui.find_child("IngameOptionsView", true, false)
	assert_object(view).override_failure_message("Missing IngameOptionsView").is_not_null()
	if view == null:
		await Helper.dispose_world(self, world)
		return

	# General page: action rows centered at page-local 147.5, slider bars at 152.
	for row in [10, 11, 12, 13, 14, 15, 16]:
		var rect: Rect2 = view.RowTextRectForTest(row)
		_close(_center_x(rect), RIGHT_CENTER, "General row %d text center" % row)
	for row in [1, 2, 3, 6, 7]:
		assert_bool(bool(view.RowIsBarForTest(row))).is_true()
		var label_rect: Rect2 = view.RowTextRectForTest(row)
		_close(_center_x(label_rect), SLIDER_LABEL_CENTER, "General bar row %d label center" % row)
		var bar_rect: Rect2 = view.RowBarRectForTest(row)
		_close(bar_rect.position.x - PAGE_X, BAR_LEFT, "General bar row %d left" % row)
		_close(bar_rect.size.x, BAR_WIDTH, "General bar row %d width" % row)
		_close(bar_rect.size.y, BAR_HEIGHT, "General bar row %d height" % row)

	# Moving Music slider updates the live label and persists the value.
	view.SetBarValueForTest(1, 0.42)
	await get_tree().process_frame
	assert_str(str(view.RowTextForTest(1))).contains("42%")
	_close(float(ui.MusicVolumeForTest), 0.42, "Music volume live value", 0.001)
	_close(_center_x(view.RowTextRectForTest(1)), SLIDER_LABEL_CENTER, "Music label center after change")

	# Interface page keeps the same Map Scale slider geometry.
	view.TriggerLeft(1)
	await get_tree().process_frame
	for row in [0, 1, 2, 3, 4, 5, 6, 8, 9, 10, 11, 12, 13]:
		if row == 7:
			continue
		_close(_center_x(view.RowTextRectForTest(row)), RIGHT_CENTER, "Interface row %d center" % row)
	assert_bool(bool(view.RowIsBarForTest(7))).is_true()
	_close(_center_x(view.RowTextRectForTest(7)), SLIDER_LABEL_CENTER, "Map scale label center")
	var map_bar: Rect2 = view.RowBarRectForTest(7)
	_close(map_bar.position.x - PAGE_X, BAR_LEFT, "Map scale bar left")
	_close(map_bar.size.x, BAR_WIDTH, "Map scale bar width")
	assert_str(str(view.RowTextForTest(6))).contains(
		str(TranslationServer.translate("Main.UI.MinimapFrame_Default")))

	# Cursor page bars are shifted left by num2=60: right edge outer 600 => page 225.
	view.TriggerLeft(3)
	await get_tree().process_frame
	for row in [1, 2, 3, 6, 7, 8, 9]:
		var bar_rect: Rect2 = view.RowBarRectForTest(row)
		_close(bar_rect.position.x - PAGE_X + bar_rect.size.x, 225.0, "Cursor bar %d right edge" % row)
		_close(bar_rect.size.x, BAR_WIDTH, "Cursor bar %d width" % row)
	await Helper.dispose_world(self, world)
