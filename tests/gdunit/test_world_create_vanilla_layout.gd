extends GdUnitTestSuite

# Regression for UI-WORLD-CREATION-VANILLA-DIALOG-LAYOUT:
# Vanilla UIWorldCreation.BuildPage:
# - root 500x452 fixed Top=152, centered
# - UIPanel 500x298 at root Top=50 (screen y 202..500)
# - info content 480x278 (L/R10, top8, bottom12 => origin screen 210)
# - name/seed plates x=88 y=0/44 w392 h40; preview x=396 y=0 84x84
# - 48px option rows at y=94/142/190 with 34px-tall size(4x117w: Small/Medium/Large/Infinite)/difficulty(4x117w)/evil(3x152w)
# - description panel y=240 480x40 with left-aligned text
# - Back/Create 240x50 at root bottom Top=-45 (screen y 509..559) 20px gap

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
	var worlds: Control = menu.get_node("WorldChoose")
	worlds.LoadAndShow()
	worlds.OnNewWorldPressed()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	return [menu, worlds]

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
	var worlds: Control = holder[1]
	var dialog := worlds.get_node("CreateDialog") as Control
	var panel := dialog.find_child("DialogPanel", true, false) as Control
	var layout := worlds.find_child("CreationLayout", true, false) as Control
	assert_object(dialog).is_not_null()
	assert_object(panel).is_not_null()
	assert_object(layout).is_not_null()
	if dialog == null or panel == null or layout == null:
		menu.queue_free()
		return
	var w := float(view_size.x)
	var x0 := (w - 500.0) * 0.5
	var lx := x0 + 10.0
	var ly := 210.0
	_assert_rect(dialog, Rect2(x0, 152.0, 500.0, 452.0), "CreateDialog %s" % str(view_size))
	_assert_rect(panel, Rect2(x0, 202.0, 500.0, 298.0), "DialogPanel %s" % str(view_size))
	_assert_rect(layout, Rect2(lx, ly, 480.0, 278.0), "CreationLayout %s" % str(view_size))

	_assert_rect(worlds.find_child("RandNameBtn", true, false) as Control, Rect2(lx, ly, 40.0, 40.0), "RandNameBtn")
	_assert_rect(worlds.find_child("NamePanel", true, false) as Control, Rect2(lx + 88.0, ly, 392.0, 40.0), "NamePanel")
	_assert_rect(worlds.find_child("RandSeedBtn", true, false) as Control, Rect2(lx, ly + 44.0, 40.0, 40.0), "RandSeedBtn")
	_assert_rect(worlds.find_child("SeedPanel", true, false) as Control, Rect2(lx + 88.0, ly + 44.0, 392.0, 40.0), "SeedPanel")
	_assert_rect(worlds.find_child("WorldPreview", true, false) as Control, Rect2(lx + 396.0, ly, 84.0, 84.0), "WorldPreview")

	var size_ids := ["Small", "Medium", "Large", "Infinite"]
	for i in size_ids.size():
		var b := worlds.find_child("Size_%s" % size_ids[i], true, false) as Control
		_assert_rect(b, Rect2(lx + i * 121.0, ly + 94.0, 117.0, 34.0), "Size_%s" % size_ids[i])
	var diff_ids := ["Journey", "Classic", "Expert", "Master"]
	for i in diff_ids.size():
		var b := worlds.find_child("Diff_%s" % diff_ids[i], true, false) as Control
		_assert_rect(b, Rect2(lx + i * 121.0, ly + 142.0, 117.0, 34.0), "Diff_%s" % diff_ids[i])
	var evil_ids := ["Random", "Corruption", "Crimson"]
	for i in evil_ids.size():
		var b := worlds.find_child("Evil_%s" % evil_ids[i], true, false) as Control
		_assert_rect(b, Rect2(lx + i * 164.0, ly + 190.0, 152.0, 34.0), "Evil_%s" % evil_ids[i])

	_assert_rect(worlds.find_child("DescriptionBox", true, false) as Control, Rect2(lx, ly + 240.0, 480.0, 40.0), "DescriptionBox")
	var desc := worlds.find_child("DescriptionLabel", true, false) as Label
	assert_object(desc).is_not_null()
	if desc != null:
		assert_int(desc.horizontal_alignment).is_equal(HORIZONTAL_ALIGNMENT_LEFT)

	var buttons := dialog.get_node("Buttons") as Control
	var cancel := buttons.find_child("CancelButton", true, false) as Control
	var create := buttons.find_child("CreateButton", true, false) as Control
	_assert_rect(buttons, Rect2(x0, 509.0, 500.0, 50.0), "Buttons")
	_assert_rect(cancel, Rect2(x0, 509.0, 240.0, 50.0), "CancelButton")
	_assert_rect(create, Rect2(x0 + 260.0, 509.0, 240.0, 50.0), "CreateButton")

	menu.queue_free()
	await get_tree().process_frame

func test_world_creation_vanilla_layout_across_viewports() -> void:
	await _assert_creation(Vector2i(1536, 900))
	await _assert_creation(Vector2i(1280, 720))
	await _assert_creation(Vector2i(1024, 768))
	get_tree().root.size = Vector2i(1536, 900)
