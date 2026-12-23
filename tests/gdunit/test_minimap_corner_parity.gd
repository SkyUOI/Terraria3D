extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-MINIMAP-CORNER-FRAME-VANILLA-PARITY:
# Vanilla MinimapFrame Default template + Main.DrawInventory map mode icons.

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


func _close(actual: float, expected: float, message: String, epsilon: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func _vec_close(actual: Vector2, expected: Vector2, message: String, epsilon: float = 0.01) -> void:
	_close(actual.x, expected.x, message + ".x", epsilon)
	_close(actual.y, expected.y, message + ".y", epsilon)


func test_minimap_corner_frame_buttons_and_mode_bar_match_vanilla() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	var map = ui.find_child("MinimapWidget", true, false)
	assert_object(map).is_not_null()
	if map == null:
		await Helper.dispose_world(self, world)
		return

	var virtual_width: float = float(map.size.x)
	assert_bool(virtual_width > 1000.0).override_failure_message(
		"Unexpected virtual HUD width %.1f" % virtual_width).is_true()

	# MinimapFrame Default: frame at miniMapX+4-8 / miniMapY+4-15 = (W-296, 79);
	# terrain/black backdrop offsets derived from Main.DrawMap / DrawBackground.
	_vec_close(map.CornerFrameLocalPosition, Vector2(virtual_width - 296.0, 79.0),
		"Minimap frame anchor", 0.01)
	_vec_close(map.TerrainLocalPosition, Vector2(4, 11), "Minimap terrain offset")
	_vec_close(map.MapBackdropLocalPosition, Vector2(2, 9), "Minimap black backdrop offset")
	_vec_close(map.MapBackdropSize, Vector2(244, 244), "Minimap black backdrop size")

	var xform: Transform2D = map.get_global_transform_with_canvas()
	var global_scale: Vector2 = map.get_global_transform().get_scale()
	var corner_global: Rect2 = map.CornerFrameGlobalRectForTest
	_vec_close(corner_global.position, xform * Vector2(virtual_width - 296.0, 79.0),
		"Minimap frame physical top-left", 1.6)
	_vec_close(corner_global.size, Vector2(256, 264) * global_scale,
		"Minimap frame physical size", 1.6)

	# Baked frame buttons use standalone 18x18 hover-only overlays at vanilla template positions.
	for spec in [
		["Reset", Vector2(150, 240), Vector2(18, 18)],
		["ZoomOut", Vector2(176, 240), Vector2(18, 18)],
		["ZoomIn", Vector2(202, 240), Vector2(18, 18)],
	]:
		var kind: String = spec[0]
		var local_rect: Rect2 = map.FrameButtonLocalRectForTest(kind)
		_vec_close(local_rect.position, spec[1], kind + " local top-left")
		_vec_close(local_rect.size, spec[2], kind + " hover texture size")
		assert_bool(bool(map.FrameButtonHasNormalTextureForTest(kind))).override_failure_message(
			kind + " must not redraw a second normal button over baked frame").is_false()
		assert_bool(bool(map.FrameButtonHoverTextureLoadedForTest(kind))).override_failure_message(
			kind + " hover texture missing").is_true()

	var original_zoom: float = float(map.MapZoom)
	var zoom_in = map.find_child("ZoomIn", true, false)
	var zoom_out = map.find_child("ZoomOut", true, false)
	var reset = map.find_child("Reset", true, false)
	assert_object(zoom_in).is_not_null()
	assert_object(zoom_out).is_not_null()
	assert_object(reset).is_not_null()
	if zoom_in != null:
		zoom_in.emit_signal("pressed")
		await get_tree().process_frame
		assert_bool(float(map.MapZoom) > original_zoom).override_failure_message(
			"ZoomIn hover-area button did not zoom").is_true()
		reset.emit_signal("pressed")
		await get_tree().process_frame
		_close(float(map.MapZoom), original_zoom, "Reset restores original zoom")
		zoom_out.emit_signal("pressed")
		await get_tree().process_frame
		assert_bool(float(map.MapZoom) < original_zoom).override_failure_message(
			"ZoomOut hover-area button did not zoom").is_true()
		reset.emit_signal("pressed")
		await get_tree().process_frame

	# Main.DrawInventory mode icons at (screenWidth-440 + k*32, 40), 32x30.
	_vec_close(map.ModeBarLocalPosition, Vector2(virtual_width - 440.0, 40.0), "Mode bar anchor")
	assert_bool(bool(map.ModeBarVisibleForTest)).is_true()
	for i in range(4):
		var rect: Rect2 = map.ModeButtonLocalRectForTest(i)
		_vec_close(rect.position, Vector2(virtual_width - 440.0 + i * 32.0, 40.0),
			"MapMode_%d position" % i)
		_vec_close(rect.size, Vector2(32, 30), "MapMode_%d size" % i)

	# Alpha ladder: 120 idle, 200 active (index k matches mapStyle k-1), 255 hover.
	_close(float(map.ModeButtonAlphaForTest(0)), 120.0 / 255.0, "MapMode_0 idle alpha", 0.004)
	_close(float(map.ModeButtonAlphaForTest(1)), 120.0 / 255.0, "MapMode_1 idle alpha", 0.004)
	_close(float(map.ModeButtonAlphaForTest(2)), 200.0 / 255.0, "MapMode_2 selected alpha", 0.004)
	_close(float(map.ModeButtonAlphaForTest(3)), 120.0 / 255.0, "MapMode_3 idle alpha", 0.004)

	var mode3 = map.find_child("MapMode_3", true, false)
	assert_object(mode3).is_not_null()
	if mode3 != null:
		mode3.emit_signal("mouse_entered")
		await get_tree().process_frame
		_close(float(map.ModeButtonAlphaForTest(3)), 1.0, "hovered MapMode_3 alpha", 0.004)
		mode3.emit_signal("mouse_exited")
		await get_tree().process_frame
		_close(float(map.ModeButtonAlphaForTest(3)), 120.0 / 255.0, "unhovered MapMode_3 alpha", 0.004)
		mode3.emit_signal("pressed")
		await get_tree().process_frame
		assert_int(int(map.MapStyle)).is_equal(2)
		_close(float(map.ModeButtonAlphaForTest(3)), 200.0 / 255.0, "active overlay alpha", 0.004)
		_close(float(map.ModeButtonAlphaForTest(2)), 120.0 / 255.0, "old minimap alpha", 0.004)
		var mode2 = map.find_child("MapMode_2", true, false)
		if mode2 != null:
			mode2.emit_signal("pressed")
			await get_tree().process_frame
			assert_int(int(map.MapStyle)).is_equal(1)
			_close(float(map.ModeButtonAlphaForTest(2)), 200.0 / 255.0, "restored minimap alpha", 0.004)

	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(map.ModeBarVisibleForTest)).override_failure_message(
		"Mode bar must hide with inventory closed").is_false()
	await Helper.dispose_world(self, world)
