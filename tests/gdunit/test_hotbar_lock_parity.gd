extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-HOTBAR-LOCK-VANILLA-PARITY:
# Vanilla Main.DrawHotbarLockIcon draws Lock frame0 content 18x18 at 0.9 scale (~16.2x16.2)
# at (1.8,22.8) inside a 25x22 frame at (0,21); hover uses frame1 22x22 x0.9 = 19.8x19.8.

func _logical_rect(ui: Control, node: Control) -> Rect2:
	var hud := ui.find_child("VanillaHudRoot", true, false) as Control
	var scale := hud.scale.x
	return Rect2(node.get_global_transform().origin / scale, node.size)

func _assert_rect(ui: Control, node: Control, pos: Vector2, size: Vector2, label: String) -> void:
	assert_object(node).override_failure_message("Missing " + label).is_not_null()
	if node == null:
		return
	var rect := _logical_rect(ui, node)
	assert_bool(rect.position.distance_to(pos) < 0.85).override_failure_message(
		"%s pos %s != %s" % [label, str(rect.position), str(pos)]).is_true()
	assert_bool(rect.size.distance_to(size) < 0.85).override_failure_message(
		"%s size %s != %s" % [label, str(rect.size), str(size)]).is_true()

func test_hotbar_lock_crops_texture_and_preserves_toggle() -> void:
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	assert_bool(await Helper.wait_for_player_floor(self, player)).is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.set_physics_process(false)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame

	var lock := ui.find_child("HotbarLock", true, false) as Control
	assert_object(lock).override_failure_message("Missing HotbarLock").is_not_null()
	if lock == null:
		await Helper.dispose_world(self, world)
		return
	var icon := lock.get_child(0) as TextureRect
	var hover := lock.get_child(1) as TextureRect
	assert_object(icon).override_failure_message("Missing Lock Icon").is_not_null()
	assert_object(hover).override_failure_message("Missing Lock Hover").is_not_null()
	if icon == null or hover == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(lock.mouse_filter)).is_equal(int(Control.MOUSE_FILTER_STOP))
	_assert_rect(ui, lock, Vector2(0.1, 21.0), Vector2(19.8, 19.8), "HotbarLock")
	_assert_rect(ui, icon, Vector2(1.8, 22.8), Vector2(16.2, 16.2), "HotbarLock Icon")
	_assert_rect(ui, hover, Vector2(0.9, 21.0), Vector2(19.8, 19.8), "HotbarLock Hover")
	assert_bool(hover.visible).override_failure_message("Hover overlay must start hidden").is_false()

	# Hover frame shows/hides.
	lock.mouse_entered.emit()
	assert_bool(hover.visible).override_failure_message("Hover overlay should show on mouse_entered").is_true()
	lock.mouse_exited.emit()
	assert_bool(hover.visible).override_failure_message("Hover overlay should hide on mouse_exited").is_false()

	# Normal icon texture is cropped Lock_1 frame0 (18x18 content, not stretched 25x22).
	var icon_atlas := icon.texture as AtlasTexture
	assert_object(icon_atlas).override_failure_message("Lock icon should use cropped AtlasTexture").is_not_null()
	if icon_atlas != null:
		assert_str(icon_atlas.atlas.resource_path).is_equal("res://resources/images/Lock_1.png")
		assert_bool(icon_atlas.region.size.distance_to(Vector2(18, 18)) < 0.01).is_true()
	var hover_atlas := hover.texture as AtlasTexture
	assert_object(hover_atlas).override_failure_message("Lock hover should use cropped AtlasTexture").is_not_null()
	if hover_atlas != null:
		assert_bool(hover_atlas.region.size.distance_to(Vector2(22, 22)) < 0.01).is_true()

	# Click release toggles Lock_0/Lock_1 and swaps both textures.
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.pressed = false
	lock.gui_input.emit(click)
	await get_tree().process_frame
	var after := icon.texture as AtlasTexture
	assert_object(after).override_failure_message("Lock icon should stay AtlasTexture after click").is_not_null()
	if after != null:
		assert_str(after.atlas.resource_path).override_failure_message("First click should switch icon to Lock_0").is_equal("res://resources/images/Lock_0.png")
	lock.gui_input.emit(click)
	await get_tree().process_frame
	var back := icon.texture as AtlasTexture
	assert_object(back).override_failure_message("Lock icon should stay AtlasTexture after second click").is_not_null()
	if back != null:
		assert_str(back.atlas.resource_path).override_failure_message("Second click should switch icon back to Lock_1").is_equal("res://resources/images/Lock_1.png")

	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
