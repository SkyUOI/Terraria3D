extends GdUnitTestSuite

# Regression for UI-WORLD-SELECT-VANILLA-FRAME-LAYOUT:
# Vanilla UIWorldSelect.OnInitialize root Top=220, Width=min(screen*0.8,650),
# Height=screenHeight-220; UIPanel height=rootHeight-110; header UITextPanel Top=-40
# (~55px tall, auto width); Back/New buttons height50 at bottom Top=-45, each half
# width minus 10 (315px in 650px root => 20px gap).

const WORLDS := ["FrameWorldA", "FrameWorldB"]

func _world_dir(name: String) -> String:
	return ProjectSettings.globalize_path("user://Worlds").path_join(name)

func _wld_path(name: String) -> String:
	return ProjectSettings.globalize_path("user://Worlds").path_join(name + ".wld")

func _cleanup_world(name: String) -> void:
	var dir := _world_dir(name)
	if DirAccess.dir_exists_absolute(dir):
		DirAccess.remove_absolute(dir)
	var wld := _wld_path(name)
	if FileAccess.file_exists(wld):
		DirAccess.remove_absolute(wld)

func _write_world(name: String) -> void:
	var wld := _wld_path(name)
	DirAccess.make_dir_recursive_absolute(wld.get_base_dir())
	var f := FileAccess.open(wld, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": name,
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"IsFavorite": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()
	var dir := _world_dir(name)
	DirAccess.make_dir_recursive_absolute(dir)
	var sf := FileAccess.open(dir.path_join("world_state.json"), FileAccess.WRITE)
	sf.store_string("{\"IsHardmode\":false}")
	sf.close()

func _assert_frame(view_size: Vector2i) -> void:
	get_tree().root.size = view_size
	await get_tree().process_frame
	await get_tree().process_frame
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	get_tree().root.add_child(menu)
	get_tree().current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	await get_tree().process_frame
	await get_tree().process_frame
	var worlds: Control = menu.get_node("WorldChoose")
	worlds.LoadAndShow()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	var select_view := worlds.find_child("SelectView", true, false) as Control
	var panel := select_view.find_child("ContainerPanel", true, false) as Control
	var header := select_view.find_child("HeaderBadge", true, false) as Control
	var actions := select_view.find_child("ActionButtons", true, false) as Control
	var back := actions.find_child("BackButton", true, false) as Button
	var new_btn := actions.find_child("NewButton", true, false) as Button
	assert_object(select_view).is_not_null()
	assert_object(panel).is_not_null()
	assert_object(header).is_not_null()
	assert_object(actions).is_not_null()
	assert_object(back).is_not_null()
	assert_object(new_btn).is_not_null()
	if select_view == null or panel == null or header == null or actions == null or back == null or new_btn == null:
		menu.queue_free()
		return
	var w := float(view_size.x)
	var h := float(view_size.y)
	var expected_w := minf(650.0, w * 0.8)
	var expected_x := (w - expected_w) * 0.5
	assert_float(select_view.global_position.y).override_failure_message(
		"Vanilla root Top must be fixed 220px at %s" % str(view_size)).is_equal_approx(220.0, 0.6)
	assert_float(select_view.global_position.x).is_equal_approx(expected_x, 0.6)
	assert_float(select_view.size.x).is_equal_approx(expected_w, 0.6)
	assert_float(select_view.size.y).is_equal_approx(h - 220.0, 0.6)
	assert_float(panel.global_position.x).is_equal_approx(expected_x, 0.6)
	assert_float(panel.global_position.y).override_failure_message(
		"Vanilla container UIPanel must start at root Top=220px").is_equal_approx(220.0, 0.6)
	assert_float(panel.size.x).is_equal_approx(expected_w, 0.6)
	assert_float(panel.size.y).override_failure_message(
		"Vanilla UIPanel height must be rootHeight-110").is_equal_approx(h - 330.0, 0.6)
	assert_float(header.global_position.y).override_failure_message(
		"Vanilla header UITextPanel Top must be -40px relative to root").is_equal_approx(180.0, 0.6)
	assert_float(header.size.y).override_failure_message(
		"Vanilla header height should be ~55px").is_equal_approx(55.0, 1.0)
	assert_bool(header.size.x >= 120.0 and header.size.x <= 400.0).is_true()
	var header_center := header.global_position.x + header.size.x * 0.5
	assert_float(header_center).is_equal_approx(expected_x + expected_w * 0.5, 1.0)
	assert_bool(header.global_position.y + header.size.y > panel.global_position.y).override_failure_message(
		"Vanilla header overlaps the top of the container panel").is_true()

	assert_float(actions.global_position.y).override_failure_message(
		"Vanilla Back/New row top must be screen bottom -95 (height50, bottom gap45)").is_equal_approx(h - 95.0, 0.6)
	assert_float(actions.size.y).is_equal_approx(50.0, 0.6)
	assert_float(back.size.y).is_equal_approx(50.0, 0.6)
	assert_float(new_btn.size.y).is_equal_approx(50.0, 0.6)
	assert_float(back.size.x).override_failure_message(
		"Vanilla Back button width = 50%% parent - 10 = 315px in 650px root").is_equal_approx(expected_w * 0.5 - 10.0, 1.0)
	assert_float(new_btn.size.x).is_equal_approx(expected_w * 0.5 - 10.0, 1.0)
	assert_float(new_btn.global_position.x - (back.global_position.x + back.size.x)).override_failure_message(
		"Vanilla Back/New gap must be 20px").is_equal_approx(20.0, 1.0)
	assert_float(back.global_position.x).is_equal_approx(expected_x, 0.6)
	assert_float(new_btn.global_position.x + new_btn.size.x).is_equal_approx(expected_x + expected_w, 0.6)

	var card := select_view.find_child("WorldCard_FrameWorldA", true, false) as Control
	assert_object(card).is_not_null()
	if card != null:
		assert_bool(card.size.y >= 90.0 and card.size.y <= 108.0).is_true()
		assert_bool(card.global_position.x >= panel.global_position.x + 12.0).is_true()
		assert_bool(card.global_position.x + card.size.x <= panel.global_position.x + panel.size.x - 12.0 + 1.0).is_true()

	menu.queue_free()
	await get_tree().process_frame

func test_world_select_vanilla_frame_geometry_across_viewports() -> void:
	for w in WORLDS:
		_cleanup_world(w)
	for w in WORLDS:
		_write_world(w)
	await _assert_frame(Vector2i(1536, 900))
	await _assert_frame(Vector2i(1280, 720))
	await _assert_frame(Vector2i(1024, 768))
	for w in WORLDS:
		_cleanup_world(w)
	get_tree().root.size = Vector2i(1536, 900)
