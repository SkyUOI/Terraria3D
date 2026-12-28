extends GdUnitTestSuite

func _drain_wrappers() -> void:
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()

# Regression for UI-CHARACTER-CREATION-VANILLA-FRAME-LAYOUT:
# Vanilla UICharacterCreation.BuildPage:
# - root 500x384 fixed Top=220 centered
# - UIPanel 500x230 at root Top=50 (screen y 270..500)
# - character preview 80x80 at panel Top-70 (root y=-20 => screen 200..280)
# - 10 category tabs 40x40 at 48px pitch starting content x+10, y=274
# - info content 480x157 at y=329: name bar 480x40; body row 107 tall:
#   difficulty col 188w, 12 gap, description 280w
# - Back/Create 240x50 each at screen y 509..559 with 20px gap

func _open_create(view_size: Vector2i) -> Array:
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
	var single := menu.get_node("MainButtons/SinglePlayer") as Button
	single.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var choose: Control = menu.get_node("PlayerChoose")
	var new_btn := choose.find_child("NewButton", true, false) as Button
	new_btn.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	return [menu, choose]

func _assert_rect(c: Control, expected: Rect2, label: String, tol: float = 0.8) -> void:
	var actual := c.get_global_rect()
	assert_float(actual.position.x).override_failure_message(
		"%s x expected %.1f got %.1f (rect %s vs %s)" % [label, expected.position.x, actual.position.x, str(actual), str(expected)]
	).is_equal_approx(expected.position.x, tol)
	assert_float(actual.position.y).override_failure_message(
		"%s y expected %.1f got %.1f (rect %s vs %s)" % [label, expected.position.y, actual.position.y, str(actual), str(expected)]
	).is_equal_approx(expected.position.y, tol)
	assert_float(actual.size.x).override_failure_message(
		"%s width expected %.1f got %.1f (rect %s vs %s)" % [label, expected.size.x, actual.size.x, str(actual), str(expected)]
	).is_equal_approx(expected.size.x, tol)
	assert_float(actual.size.y).override_failure_message(
		"%s height expected %.1f got %.1f (rect %s vs %s)" % [label, expected.size.y, actual.size.y, str(actual), str(expected)]
	).is_equal_approx(expected.size.y, tol)

func _assert_creation(view_size: Vector2i) -> void:
	var holder: Array = await _open_create(view_size)
	var menu: Node = holder[0]
	var choose: Control = holder[1]
	var dialog := choose.get_node_or_null("AuthenticCreateView") as Control
	assert_object(dialog).is_not_null()
	if dialog == null:
		menu.queue_free()
		return
	if not dialog.visible:
		choose.OnNewPlayerPressed()
		await get_tree().process_frame
		await get_tree().process_frame
	var panel := dialog.find_child("DialogPanel", true, false) as Control
	var preview := dialog.find_child("StandingCharacterPreview", true, false) as Control
	var tabs := dialog.find_child("CategoryTabs", true, false) as Control
	var name_bar := dialog.find_child("NameBar", true, false) as Control
	var body_row := dialog.find_child("BodyRow", true, false) as Control
	var diff_col := dialog.find_child("DifficultyColumn", true, false) as Control
	var desc_box := dialog.find_child("DescriptionBox", true, false) as Control
	var buttons := dialog.get_node("Buttons") as Control
	var cancel := buttons.find_child("CancelButton", true, false) as Control
	var create := buttons.find_child("CreateButton", true, false) as Control
	for c in [panel, preview, tabs, name_bar, body_row, diff_col, desc_box, buttons, cancel, create]:
		assert_object(c).is_not_null()
	if panel == null or preview == null or tabs == null or name_bar == null or body_row == null \
			or diff_col == null or desc_box == null or buttons == null or cancel == null or create == null:
		menu.queue_free()
		return
	var w := float(view_size.x)
	var x0 := (w - 500.0) * 0.5
	_assert_rect(dialog, Rect2(x0, 220.0, 500.0, 384.0), "CreateDialog %s" % str(view_size))
	_assert_rect(panel, Rect2(x0, 270.0, 500.0, 230.0), "DialogPanel %s" % str(view_size))
	_assert_rect(preview, Rect2(x0 + 210.0, 200.0, 80.0, 80.0), "StandingCharacterPreview")
	_assert_rect(tabs, Rect2(x0 + 10.0, 274.0, 480.0, 40.0), "CategoryTabs")
	for i in 10:
		var tab := dialog.find_child("CharTab_%d" % i, true, false) as Control
		_assert_rect(tab, Rect2(x0 + 10.0 + i * 48.0, 274.0, 40.0, 40.0), "CharTab_%d" % i)
	_assert_rect(name_bar, Rect2(x0 + 10.0, 329.0, 480.0, 40.0), "NameBar")
	_assert_rect(diff_col, Rect2(x0 + 10.0, 379.0, 188.0, 107.0), "DifficultyColumn")
	_assert_rect(desc_box, Rect2(x0 + 210.0, 379.0, 280.0, 107.0), "DescriptionBox")
	var ids := ["Journey", "Classic", "Mediumcore", "Hardcore"]
	for i in ids.size():
		var b := dialog.find_child("CharDiff_%s" % ids[i], true, false) as Control
		_assert_rect(b, Rect2(x0 + 10.0, 379.0 + i * 26.75, 188.0, 26.75), "CharDiff_%s" % ids[i], 1.2)
	_assert_rect(buttons, Rect2(x0, 509.0, 500.0, 50.0), "Buttons")
	_assert_rect(cancel, Rect2(x0, 509.0, 240.0, 50.0), "CancelButton")
	_assert_rect(create, Rect2(x0 + 260.0, 509.0, 240.0, 50.0), "CreateButton")

	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()

func test_character_creation_vanilla_layout_across_viewports() -> void:
	await _assert_creation(Vector2i(1536, 900))
	await _assert_creation(Vector2i(1280, 720))
	await _assert_creation(Vector2i(1024, 768))
	get_tree().root.size = Vector2i(1536, 900)
