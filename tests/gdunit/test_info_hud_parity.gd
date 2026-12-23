extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-INFO-HUD-VANILLA-PARITY:
# Vanilla Main.DrawInfoAccs / GetInfoAccIconPosition / ShouldDrawInfoIconsHorizontally.

const INFO_ITEMS := [
	"CopperWatch", "WeatherRadio", "Sextant", "FishermansGuide", "Compass", "DepthMeter",
	"Radar", "TallyCounter", "MetalDetector", "LifeformAnalyzer", "Stopwatch", "DPSMeter",
]


func _spawn_world() -> Array:
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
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
	player.ClearMainInventory()
	for item_id in INFO_ITEMS:
		player.GiveItem(item_id, 1)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]


func _close(actual: float, expected: float, message: String, epsilon: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func _vec_close(actual: Vector2, expected: Vector2, message: String, epsilon: float = 0.01) -> void:
	_close(actual.x, expected.x, message + ".x", epsilon)
	_close(actual.y, expected.y, message + ".y", epsilon)


func _resize(world: Node, ui: Control, width: int, height: int) -> void:
	get_tree().root.size = Vector2i(width, height)
	for _i in range(4):
		await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	world.get_node("SpawnManager/SpawnTimer").stop()
	await get_tree().process_frame


func _vanilla_vertical_pos(index: int, width: float, mh: int, equipment_tab: bool) -> Vector2:
	var num := 31
	var x := 697.0 - num * 4.0 + width - 800.0 + 20.0 * (index % 2)
	var y := 114.0 + mh + num * 7.0 + 15.0 + 20.0 * (index >> 1) + 8.0 * (index >> 2) - 20.0
	if equipment_tab:
		x += num + 15.0
		y -= num
	return Vector2(roundf(x), roundf(y))


func test_info_hud_layout_compression_resolutions_and_map_styles() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var hud: Control = ui.find_child("VanillaHudRoot", true, false)
	var map = ui.find_child("MinimapWidget", true, false)
	assert_object(hud).is_not_null()
	assert_object(map).is_not_null()
	if hud == null or map == null:
		await Helper.dispose_world(self, world)
		return
	var original_locale: String = TranslationServer.get_locale()
	while int(map.MapStyle) != 1:
		map.ToggleMinimapVisible()
		await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	await get_tree().process_frame
	var w: float = hud.size.x
	var h: float = hud.size.y

	# 1536x900, inventory closed, corner minimap: vanilla rows at screenWidth-280,
	# Y = 94 + 22 * vanillaTypeSlot + 261; text at X+20 / iconY-4, Mouse_Text 18.
	assert_int(int(ui.ActiveInfoDisplayCount)).is_equal(12)
	assert_int(int(ui.VisibleInfoDisplayCount)).is_equal(12)
	_vec_close(ui.InfoRowIconPositionForTest(0), Vector2(w - 280.0, 355.0), "row0 icon closed")
	_vec_close(ui.InfoRowTextPositionForTest(0), Vector2(w - 260.0, 351.0), "row0 text closed")
	_vec_close(ui.InfoRowIconPositionForTest(3), Vector2(w - 280.0, 355.0 + 66.0), "row3 icon closed")
	_vec_close(ui.InfoRowIconPositionForTest(11), Vector2(w - 280.0, 355.0 + 242.0), "row11 icon closed")
	for i in range(12):
		assert_int(int(ui.InfoRowSlotForTest(i))).is_equal(i)
	assert_int(ui.InfoRowFontSizeForTest(0)).is_equal(18)
	var row0: Control = ui.find_child("InfoRow_0", true, false)
	assert_object(row0).is_not_null()
	if row0 != null:
		assert_vector(row0.size).is_equal(Vector2(14, 14))
		assert_vector(row0.get_node("Icon").position).is_equal(Vector2.ZERO)
		assert_vector(row0.get_node("HoverMark").position).is_equal(Vector2(-2, -2))
		assert_vector(row0.get_node("HoverMark").size).is_equal(Vector2(18, 18))

	# Text compression: 215px cap and the vanilla < 0.58 vertical scale branch.
	var text_label: Label = row0.get_node("Text")
	var font: Font = text_label.get_theme_font("font")
	assert_object(font).is_not_null()
	_vec_close(ui.ComputeInfoTextScaleForTest("12:00"), Vector2.ONE, "short text keeps 1:1 scale")
	var sample_a := ""
	for _i in range(60):
		sample_a += "W"
		if font.get_string_size(sample_a, HORIZONTAL_ALIGNMENT_LEFT, -1, 18).x > 240.0:
			break
	var width_a: float = font.get_string_size(sample_a, HORIZONTAL_ALIGNMENT_LEFT, -1, 18).x
	assert_bool(width_a > 215.0 and width_a < 371.0).override_failure_message(
		"sample A width %.1f should be in 215..371" % width_a).is_true()
	var scale_a: Vector2 = ui.ComputeInfoTextScaleForTest(sample_a)
	_vec_close(scale_a, Vector2(215.0 / width_a, 1.0), "215px width ratio", 0.001)
	var sample_b := ""
	for _i in range(80):
		sample_b += "W"
	var width_b: float = font.get_string_size(sample_b, HORIZONTAL_ALIGNMENT_LEFT, -1, 18).x
	assert_bool(215.0 / width_b < 0.58).override_failure_message(
		"sample B ratio %.3f should trigger < 0.58 branch" % (215.0 / width_b)).is_true()
	var scale_b: Vector2 = ui.ComputeInfoTextScaleForTest(sample_b)
	var expected_bx: float = 215.0 / width_b
	_vec_close(scale_b, Vector2(expected_bx, 1.0 - expected_bx / 3.0), "0.58 scale branch", 0.001)
	_close(ui.InfoMaxTextWidthForTest, 215.0, "default max info text width")

	# Hiding a row keeps its vanilla fixed slot position when inventory is closed.
	player.SetInfoHidden(0, true)
	ui.RefreshInfoHudForTest()
	assert_int(int(ui.VisibleInfoDisplayCount)).is_equal(11)
	assert_int(int(ui.InfoRowSlotForTest(0))).is_equal(1)
	assert_str(ui.InfoRowLabel(0)).is_not_equal(_tr_key("Legacy.LegacyInterface.95"))
	_vec_close(ui.InfoRowIconPositionForTest(0), Vector2(w - 280.0, 355.0 + 22.0), "hidden row leaves fixed slot gap")
	player.SetInfoHidden(0, false)
	ui.RefreshInfoHudForTest()

	# Vanilla screenHeight < 650 step is 20px.
	await _resize(world, ui, 1024, 600)
	if get_viewport().get_visible_rect().size.y < 650.0:
		_vec_close(ui.InfoRowIconPositionForTest(1), Vector2(hud.size.x - 280.0, 355.0 + 20.0),
			"compact 20px row step when height < 650")

	# 1536x900 inventory open, corner minimap: ShouldDrawInfoIconsHorizontally true,
	# fixed left-to-right row starting at screenWidth-290 (not right aligned).
	await _resize(world, ui, 1536, 900)
	w = hud.size.x
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	assert_bool(ui.InfoHorizontalLayoutForTest).override_failure_message(
		"1536x900 height >= 820 should use horizontal info row").is_true()
	_vec_close(ui.InfoRowIconPositionForTest(0), Vector2(w - 290.0, 355.0), "inventory row0 horizontal")
	_vec_close(ui.InfoRowIconPositionForTest(1), Vector2(w - 270.0, 355.0), "inventory row1 horizontal")
	_vec_close(ui.InfoRowIconPositionForTest(11), Vector2(w - 70.0, 355.0), "inventory row11 horizontal")
	assert_bool(row0.get_node("Text").visible).is_false()

	# Hide a row in inventory: icons stay in original order/positions; dimmed color.
	player.SetInfoHidden(0, true)
	ui.RefreshInfoHudForTest()
	assert_bool(ui.InfoRowHidden(0)).is_true()
	assert_int(int(ui.VisibleInfoDisplayCount)).is_equal(12)
	_vec_close(ui.InfoRowIconPositionForTest(0), Vector2(w - 290.0, 355.0), "hidden icon keeps slot in inventory")
	player.SetInfoHidden(0, false)
	ui.RefreshInfoHudForTest()

	# 1280x720 (< 820) with minimap style 1: vertical two-column fallback grid
	# at X = W-227+20*(d%2), Y = 326 + mH + 20*(d/2) + 8*(d/4).
	await _resize(world, ui, 1280, 720)
	w = hud.size.x
	h = hud.size.y
	var mh_720: int = min(256, max(0, int(h) - 600))
	ui.RefreshInfoHudForTest()
	assert_bool(ui.InfoHorizontalLayoutForTest).override_failure_message(
		"1280x720 height < 820 with minimap must use vertical fallback").is_false()
	for i in range(12):
		_vec_close(ui.InfoRowIconPositionForTest(i), _vanilla_vertical_pos(i, w, mh_720, false),
			"720p vertical row %d" % i)
	assert_vector(row0.get_node("Icon").position).is_equal(Vector2.ZERO)

	# EquipPage == 2 (project Equipment utility tab) shifts +46 X / -31 Y.
	var equipment_tab = ui.find_child("Equipment", true, false)
	assert_object(equipment_tab).is_not_null()
	if equipment_tab != null:
		equipment_tab.emit_signal("pressed")
		await get_tree().process_frame
		ui.RefreshInfoHudForTest()
		_vec_close(ui.InfoRowIconPositionForTest(0), _vanilla_vertical_pos(0, w, mh_720, true),
			"equipment page vertical row0")
		_vec_close(ui.InfoRowIconPositionForTest(11), _vanilla_vertical_pos(11, w, mh_720, true),
			"equipment page vertical row11")
		equipment_tab.emit_signal("pressed")
		await get_tree().process_frame
		ui.RefreshInfoHudForTest()

	# 1024x768 (< 820) style 1: vertical; overlay style 2 / off style 0 at same
	# size (width >= 855) returns to horizontal and drops the minimap offset.
	await _resize(world, ui, 1024, 768)
	w = hud.size.x
	h = hud.size.y
	var mh_768: int = min(256, max(0, int(h) - 600))
	ui.RefreshInfoHudForTest()
	assert_bool(ui.InfoHorizontalLayoutForTest).is_false()
	_vec_close(ui.InfoRowIconPositionForTest(0), _vanilla_vertical_pos(0, w, mh_768, false),
		"1024x768 vertical row0")
	map.ToggleMinimapVisible()
	await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	assert_int(int(map.MapStyle)).is_equal(2)
	assert_bool(ui.InfoHorizontalLayoutForTest).override_failure_message(
		"overlay map style != 1 with width 1024 >= 855 is horizontal").is_true()
	_vec_close(ui.InfoRowIconPositionForTest(0), Vector2(w - 290.0, 94.0),
		"overlay style horizontal row0 without +261")
	map.ToggleMinimapVisible()
	await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	assert_int(int(map.MapStyle)).is_equal(0)
	assert_bool(ui.InfoHorizontalLayoutForTest).is_true()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	_vec_close(ui.InfoRowIconPositionForTest(0), Vector2(w - 280.0, 94.0),
		"map off closed row0 no minimap offset")
	map.ToggleMinimapVisible()
	await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	assert_int(int(map.MapStyle)).is_equal(1)
	_vec_close(ui.InfoRowIconPositionForTest(0), Vector2(w - 280.0, 355.0),
		"minimap restored closed row0 +261")

	# Russian culture: non-inventory StartX = -50 and max text width 265.
	TranslationServer.set_locale("ru-RU")
	ui.RefreshInfoHudForTest()
	_vec_close(ui.InfoRowIconPositionForTest(0), Vector2(w - 330.0, 355.0), "Russian StartX -50")
	_vec_close(ui.InfoRowTextPositionForTest(0), Vector2(w - 310.0, 351.0), "Russian text X")
	_close(ui.InfoMaxTextWidthForTest, 265.0, "Russian extra text width")
	TranslationServer.set_locale(original_locale)
	ui.RefreshInfoHudForTest()
	_vec_close(ui.InfoRowIconPositionForTest(0), Vector2(w - 280.0, 355.0), "locale restored")
	_close(ui.InfoMaxTextWidthForTest, 215.0, "locale restored text width")

	await Helper.dispose_world(self, world)


func _tr_key(key: String) -> String:
	return str(TranslationServer.translate(key))
